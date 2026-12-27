using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace WaveStudio
{
    internal class LinkError : Exception
    {
        internal LinkError(string message) : base(message) { }
    }

    internal interface IChannel : IDisposable
    {
        event Action<Frame> Received;
        event Action Disconnected;
        bool Connected { get; }
        Task Send(byte[] message, CancellationToken token);
        Task Close();
    }

    internal static class Deadline
    {
        internal static async Task<T> Within<T>(Task<T> task, int ms, CancellationToken token)
        {
            using (var timer = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                var delayed = Task.Delay(ms, timer.Token);
                if (await Task.WhenAny(task, delayed).ConfigureAwait(false) != task)
                {
                    Observe(task);
                    token.ThrowIfCancellationRequested();
                    throw new TimeoutException("Наушники не ответили вовремя.");
                }
                timer.Cancel();
                return await task.ConfigureAwait(false);
            }
        }

        static async void Observe<T>(Task<T> pending)
        {
            try
            {
                var result = await pending.ConfigureAwait(false);
                if (result is IDisposable resource) resource.Dispose();
                else if (result is GattDeviceServicesResult services)
                    foreach (var service in services.Services) service.Dispose();
            }
            catch { /* The original caller has already timed out. */ }
        }
    }

    internal sealed class BleChannel : IChannel
    {
        BluetoothLEDevice device;
        GattDeviceService service;
        GattCharacteristic writer, reader;
        volatile bool ready, subscribed, closed;
        public event Action<Frame> Received;
        public event Action Disconnected;

        public bool Connected
        {
            get
            {
                try { return !closed && ready && device != null && device.ConnectionStatus == BluetoothConnectionStatus.Connected; }
                catch { return false; }
            }
        }

        static byte[] Bytes(IBuffer buffer)
        {
            if (buffer == null || buffer.Length > 2048) return new byte[0];
            var bytes = new byte[buffer.Length];
            using (var reader = DataReader.FromBuffer(buffer)) reader.ReadBytes(bytes);
            return bytes;
        }

        internal static async Task CheckRadio(CancellationToken token)
        {
            var adapter = await Deadline.Within(BluetoothAdapter.GetDefaultAsync().AsTask(), 4500, token);
            if (adapter == null) throw new LinkError("Windows не видит адаптер Bluetooth. Проверьте его подключение.");
            if (!adapter.IsLowEnergySupported || !adapter.IsCentralRoleSupported)
                throw new LinkError("Для управления нужен адаптер с поддержкой Bluetooth LE.");
            try
            {
                var radio = await Deadline.Within(adapter.GetRadioAsync().AsTask(), 2500, token);
                if (radio != null && (radio.State == RadioState.Off || radio.State == RadioState.Disabled))
                    throw new LinkError("Включите Bluetooth в параметрах Windows.");
            }
            catch (UnauthorizedAccessException) { /* Optional radio state, scanning still works. */ }
        }

        internal sealed class Candidate
        {
            internal ulong Address;
            internal BluetoothAddressType Type;
            internal bool Hint;
        }

        static async Task TryRecent(TaskCompletionSource<Candidate> signal, HashSet<ulong> excluded, CancellationToken token)
        {
            try
            {
                await Task.Delay(3200, token);
                if(signal.Task.IsCompleted)return;
                ulong address=Classic.RecentHint();
                if(address!=0&&!excluded.Contains(address))
                    signal.TrySetResult(new Candidate{Address=address,Type=BluetoothAddressType.Random,Hint=true});
            }
            catch(OperationCanceledException){ }
        }
        // Windows sometimes knows the current LE address but throttles duplicate
        // adverts. Ask it specifically for Wave Buds while the watcher is active.
        static async Task FromWindows(TaskCompletionSource<Candidate> signal, HashSet<ulong> skip, CancellationToken token)
        {
            try
            {
                await Task.Delay(1200, token);
                if (signal.Task.IsCompleted) return;
                const string key = "System.Devices.Aep.DeviceAddress";
                const string type = "System.Devices.Aep.Bluetooth.Le.AddressType";
                const string present = "System.Devices.Aep.IsPresent";
                var result = await DeviceInformation.FindAllAsync(
                    BluetoothLEDevice.GetDeviceSelectorFromDeviceName("JBL WAVE BUDS-LE"),
                    new[] { key, type, present }, DeviceInformationKind.AssociationEndpoint).AsTask(token);
                foreach (var dev in result)
                {
                    if (!dev.Name.Equals("JBL WAVE BUDS-LE", StringComparison.OrdinalIgnoreCase)) continue;
                    if (dev.Properties.TryGetValue(present, out object isPresent) && isPresent is bool b && !b) continue;
                    if (!dev.Properties.TryGetValue(key, out object raw) || !(raw is string text)) continue;
                    if (!ulong.TryParse(text.Replace(":", "").Replace("-", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong address)) continue;
                    if (address == 0 || skip.Contains(address)) continue;
                    var kind = BluetoothAddressType.Random;
                    if (dev.Properties.TryGetValue(type, out object addressType) && addressType != null && Convert.ToInt32(addressType) == 0)
                        kind = BluetoothAddressType.Public;
                    signal.TrySetResult(new Candidate { Address = address, Type = kind, Hint = true });
                }
            }
            catch { /* Enumeration is a fallback, the watcher still runs. */ }
        }

        internal static async Task<Candidate> Discover(HashSet<ulong> skip, int ms, bool recent, CancellationToken token)
        {
            var signal = new TaskCompletionSource<Candidate>(TaskCreationOptions.RunContinuationsAsynchronously);
            var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
            var excluded = new HashSet<ulong>(skip);
            watcher.Received += (w, args) =>
            {
                try
                {
                    if (excluded.Contains(args.BluetoothAddress)) return;
                    foreach (var section in args.Advertisement.GetSectionsByType(0x16))
                        if (Protocol.IsOurAdvertisement(Bytes(section.Data)))
                            signal.TrySetResult(new Candidate { Address = args.BluetoothAddress, Type = args.BluetoothAddressType });
                }
                catch (Exception) { /* A truncated or expired advertisement can be ignored. */ }
            };
            watcher.Stopped += (w, args) =>
            {
                if (args.Error != BluetoothError.Success)
                    signal.TrySetException(new LinkError("Поиск Bluetooth остановлен. Проверьте адаптер и разрешения Windows."));
            };
            using (var pending = CancellationTokenSource.CreateLinkedTokenSource(token))
            try
            {
                watcher.Start();
                _ = FromWindows(signal, excluded, pending.Token);
                if(recent) _ = TryRecent(signal, excluded, pending.Token);
                return await Deadline.Within(signal.Task, ms, token);
            }
            catch (TimeoutException)
            {
                throw new LinkError("Нет сигнала управления. Достаньте наушники из кейса и закройте JBL Headphones на телефоне.");
            }
            finally { pending.Cancel(); try { watcher.Stop(); } catch { } }
        }

        internal async Task Open(Candidate target, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            device = await Deadline.Within(BluetoothLEDevice.FromBluetoothAddressAsync(target.Address, target.Type).AsTask(), 8500, token);
            if (device == null) throw new LinkError("Windows не открыла канал Bluetooth LE. Проверьте доступ к Bluetooth.");
            var services = await Deadline.Within(device.GetGattServicesForUuidAsync(Protocol.Service, BluetoothCacheMode.Uncached).AsTask(), 10000, token);
            service = services.Services.FirstOrDefault();
            foreach (var extra in services.Services.Skip(1)) extra.Dispose();
            if (services.Status != GattCommunicationStatus.Success || service == null)
                throw new LinkError("Сервис управления JBL недоступен. Закройте приложения на телефоне и повторите подключение.");
            var chars = await Deadline.Within(service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(), 8500, token);
            if (chars.Status != GattCommunicationStatus.Success) throw new LinkError("Не удалось прочитать характеристики Bluetooth.");
            reader = chars.Characteristics.FirstOrDefault(c => c.Uuid == Protocol.Notify);
            writer = chars.Characteristics.FirstOrDefault(c => c.Uuid == Protocol.Write);
            if (reader == null || writer == null || (reader.CharacteristicProperties & GattCharacteristicProperties.Notify) == 0
                || (writer.CharacteristicProperties & GattCharacteristicProperties.Write) == 0)
                throw new LinkError("Эта версия устройства не поддерживает управление Wave Buds.");
            reader.ValueChanged += Notification;
            device.ConnectionStatusChanged += Status;
            var status = await Deadline.Within(reader.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(), 7000, token);
            if (status != GattCommunicationStatus.Success)
                throw new LinkError("Не удалось получать ответы от наушников. Освободите канал Bluetooth LE.");
            subscribed = ready = true;
        }

        void Status(BluetoothLEDevice source, object args)
        {
            if (!ready || closed) return;
            try
            {
                if (source.ConnectionStatus != BluetoothConnectionStatus.Disconnected) return;
                ready = false;
                Disconnected?.Invoke();
            }
            catch (ObjectDisposedException) { }
        }

        void Notification(GattCharacteristic source, GattValueChangedEventArgs args)
        {
            if (closed) return;
            try
            {
                var frame = Frame.Read(Bytes(args.CharacteristicValue));
                if (frame != null) Received?.Invoke(frame);
            }
            catch (ObjectDisposedException) { }
        }

        public async Task Send(byte[] message, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!Connected || writer == null) throw new LinkError("Потеряна связь с наушниками.");
            using (var dw = new DataWriter())
            {
                dw.WriteBytes(message);
                var result = await Deadline.Within(writer.WriteValueAsync(dw.DetachBuffer(), GattWriteOption.WriteWithResponse)
                    .AsTask(), 5500, token);
                if (result != GattCommunicationStatus.Success) throw new LinkError("Наушники не приняли команду Bluetooth.");
            }
        }

        public async Task Close()
        {
            try
            {
                if (subscribed && Connected && reader != null)
                    await Deadline.Within(reader.WriteClientCharacteristicConfigurationDescriptorAsync(
                        GattClientCharacteristicConfigurationDescriptorValue.None).AsTask(), 1000, CancellationToken.None);
            }
            catch { }
            finally { Dispose(); }
        }
        public void Dispose()
        {
            if (closed) return;
            closed = true;
            ready = false;
            try { if (reader != null) reader.ValueChanged -= Notification; } catch { }
            try { if (device != null) device.ConnectionStatusChanged -= Status; } catch { }
            try { service?.Dispose(); } catch { }
            try { device?.Dispose(); } catch { }
        }
    }
}

