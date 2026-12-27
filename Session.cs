using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WaveStudio
{
    internal sealed class Unsupported : LinkError
    {
        internal Unsupported() : base("Прошивка не поддерживает эту команду.") { }
    }

    // Only a verified session can issue settings. There is one in-flight request
    // per earbud pair. Unsolicited battery/mode updates never complete other requests.
    internal sealed class Session : IDisposable
    {
        readonly object sync = new object();
        readonly IChannel channel;
        readonly Headset current = new Headset();
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        readonly TaskCompletionSource<Identity> identification = new TaskCompletionSource<Identity>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource<bool> disconnect = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<Frame> response;
        Feature expected;
        byte command;
        bool expectAck, fullMapping;
        volatile bool verified, disposed;
        internal event Action<Headset> Changed;
        internal Task Lost => disconnect.Task;
        internal bool Alive => !disposed && !Lost.IsCompleted && verified && channel.Connected;
        internal Headset Snapshot { get { lock(sync) return current.Snapshot(); } }

        internal Session(IChannel channel)
        {
            this.channel = channel;
            channel.Received += Receive;
            channel.Disconnected += OnLost;
        }
        void OnLost()
        {
            disconnect.TrySetResult(true);
            lock (sync) response?.TrySetException(new LinkError("Соединение с наушниками прервано."));
        }

        void Receive(Frame frame)
        {
            if (disposed) return;
            Headset snapshot = null;
            lock (sync)
            {
                if (frame.Cmd == 0 && frame.Data.Length >= 2)
                {
                    if (response != null && frame.Data[0] == command)
                    {
                        if (frame.Data[1] != 0) response.TrySetException(new Unsupported());
                        else if (expectAck) response.TrySetResult(frame);
                    }
                    return;
                }
                var kind = Protocol.Kind(frame);
                if (!kind.HasValue) return;
                if (kind == Feature.Info && verified)
                {
                    var other = Identity.Decode(frame.Data);
                    if (other == null || other.Address != current.Id.Address)
                    {
                        verified = false;
                        OnLost();
                        return;
                    }
                }
                if (!current.Apply(frame)) return;
                if (kind == Feature.Info) identification.TrySetResult(current.Id);
                if (verified) snapshot = current.Snapshot();
                if (response != null && !expectAck && kind == expected && (!fullMapping || frame.Data.Length == 17))
                    response.TrySetResult(frame);
            }
            if (snapshot != null) Changed?.Invoke(snapshot);
        }

        internal async Task<bool> Verify(IEnumerable<ulong> known, CancellationToken token)
        {
            Identity identity;
            try { identity = await Deadline.Within(identification.Task, 1450, token); }
            catch (TimeoutException)
            {
                // Only a read of device info is allowed before the address check.
                await channel.Send(Protocol.Query(Feature.Info), token);
                identity = await Deadline.Within(identification.Task, 2500, token);
            }
            lock (sync)
            {
                verified = !disposed && known.Contains(identity.Address) && current.Id != null && current.Id.Address == identity.Address;
                return verified;
            }
        }

        internal static async Task<Session> Connect(Action<string> progress, CancellationToken token)
        {
            await BleChannel.CheckRadio(token);
            var paired = Classic.GetPaired();
            if (paired.Count == 0) throw new LinkError("Сначала выполните сопряжение с JBL WAVE BUDS в параметрах Bluetooth Windows.");
            var allowed = paired.Where(b => b.Connected).Select(b => b.Address).ToList();
            if (allowed.Count == 0)
            {
                if (paired.Count > 1) throw new LinkError("Подключите нужную пару JBL WAVE BUDS к Windows для воспроизведения звука.");
                allowed.Add(paired[0].Address);
            }
            var excluded = new HashSet<ulong>();
            for (int i = 0; i < 3; i++)
            {
                progress("Поиск наушников…");
                var target = await BleChannel.Discover(excluded, i == 0 ? 14000 : 9000, i==0 && paired.Any(b=>b.Connected), token);
                excluded.Add(target.Address);
                progress("Подключение…");
                var transport = new BleChannel();
                var session = new Session(transport);
                try
                {
                    await transport.Open(target, token);
                    if (await session.Verify(allowed, token))
                    {
                        progress("Чтение настроек…");
                        await session.Refresh(token);
                        if (!session.Alive) throw new LinkError("Связь прервалась во время подключения.");
                        return session;
                    }
                }
                catch (Exception) when (target.Hint && i == 0 && !token.IsCancellationRequested)
                {
                    session.Dispose();
                    continue;
                }
                catch { session.Dispose(); throw; }
                await session.Close();
            }
            throw new LinkError("Рядом найдены другие Wave Buds. Подключите свою пару к Windows.");
        }

        async Task<Frame> Transfer(Feature feature, byte[] bytes, bool ack, int ms, CancellationToken token)
        {
            if (!Alive) throw new LinkError("Наушники не подключены.");
            var tcs = new TaskCompletionSource<Frame>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (sync)
            {
                response = tcs;
                command = bytes[1];
                expected = feature;
                expectAck = ack;
                fullMapping = feature == Feature.Gestures && bytes.Length == 5;
            }
            try
            {
                await channel.Send(bytes, token);
                return await Deadline.Within(tcs.Task, ms, token);
            }
            finally { lock (sync) { if (response == tcs) response = null; } }
        }

        async Task QueryUnlocked(Feature feature, CancellationToken token)
        {
            await Transfer(feature, Protocol.Query(feature), false, 1600, token);
        }

        internal async Task Read(Feature feature, CancellationToken token)
        {
            await gate.WaitAsync(token);
            try { await QueryUnlocked(feature, token); }
            finally { gate.Release(); }
        }

        internal async Task Refresh(CancellationToken token)
        {
            await gate.WaitAsync(token);
            try
            {
                int successes = 0;
                foreach (var feature in Protocol.StartingQueries)
                {
                    try { await QueryUnlocked(feature, token); successes++; }
                    catch (TimeoutException) { if (!Alive) throw; }
                    catch (Unsupported) { }
                }
                if (successes == 0) throw new LinkError("Устройство не ответило на запрос настроек.");
            }
            finally { gate.Release(); }
        }

        internal async Task Set(Feature feature, byte[] packet, Func<Headset,bool> confirmed, CancellationToken token)
        {
            if (feature == Feature.Info || feature == Feature.Serial || feature == Feature.Power ||
                feature == Feature.Factory || feature == Feature.Battery)
                throw new InvalidOperationException("Неизменяемый параметр.");
            await gate.WaitAsync(token);
            try
            {
                if (!Alive) throw new LinkError("Наушники не подключены.");
                try
                {
                    await Transfer(feature, packet, feature == Feature.AutoOff, 1250, token);
                }
                catch (TimeoutException) { /* Some revisions save silently. Never repeat a write. */ }
                if (feature == Feature.Smart && confirmed(Snapshot)) return;
                await Task.Delay(80, token);
                try { await QueryUnlocked(feature, token); }
                catch (TimeoutException) { await QueryUnlocked(feature, token); }
                if (!confirmed(Snapshot))
                    throw new LinkError("Наушники вернули другое значение. Показана их текущая настройка.");
            }
            finally { gate.Release(); }
        }

        internal async Task PowerOff(CancellationToken token)
        {
            await gate.WaitAsync(token);
            try
            {
                if (!Alive) throw new LinkError("Нет связи с наушниками.");
                await channel.Send(Protocol.PowerOff(), token);
                await Deadline.Within(disconnect.Task, 6500, token);
            }
            finally { gate.Release(); }
        }

        internal async Task Close()
        {
            if (disposed) return;
            try { await channel.Close(); }
            finally { Dispose(); }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            channel.Received -= Receive;
            channel.Disconnected -= OnLost;
            channel.Dispose();
            OnLost();
        }
    }
}

