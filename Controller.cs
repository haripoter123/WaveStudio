using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        readonly StereoVolume stereo = new StereoVolume();
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        Session link;
        CancellationTokenSource attempt;
        Headset buds = new Headset();
        bool ready, busy, connecting, paused, shuttingDown, allowClose;
        bool CanChange => ready && !busy && !ringPending && !needStop && !SignalKnown && !shuttingDown;
        string phase = "Поиск наушников…", failure;
        DateTime retryAfter, lastSeen;
        int? awaitingSmart;
        bool restarting, poweredDown;
        int ticks;
        bool polling;
        string lastNoticeKey;
#if TEST
        bool? simulatedAudio=null;
        int simulatedLevel=0;
        bool HaveAudio => simulatedAudio ?? stereo.Available;
        int AudioReading=>simulatedAudio.HasValue?simulatedLevel:stereo.Level;
#else
        bool HaveAudio=>stereo.Available;
        int AudioReading=>stereo.Level;
#endif

        static string Explain(Exception ex)
        {
            if(ex is LinkError) return ex.Message;
            if(ex is UnauthorizedAccessException) return "Windows закрыла доступ к Bluetooth. Проверьте параметры конфиденциальности.";
            if(ex is TimeoutException) return "Нет ответа от наушников. Поднесите их ближе к компьютеру.";
            if(ex is OperationCanceledException) return "Операция отменена.";
            if(ex is InvalidOperationException && ex.Message.StartsWith("Не получена")) return ex.Message;
            return "Ошибка Bluetooth 0x"+ex.HResult.ToString("X8")+". Повторите подключение.";
        }

        void RenderState()
        {
            PaintTaskbar();
            statusLabel.Text = ready ? (busy?"Обновление…":"Подключено") :
                paused ? "Отключено" : (connecting || restarting ? phase : "Нет связи");
            statusLabel.Foreground = B(ready&&!busy ? Mint : (connecting||busy||restarting)?Orange:Muted);
            statusDot.Fill = statusLabel.Foreground;
            syncButton.IsEnabled=!busy&&!ringPending;
            syncButton.ToolTip=ready?"Обновить данные  (F5)":connecting?"Отменить поиск":"Подключить наушники  (F5)";
            syncButton.Content=Glyphs.Icon(connecting?"close":"refresh",18,Muted);
            powerButton.IsEnabled=CanChange;
            bool stopAlert=ready && (SignalKnown||needStop) && page!=3;
            offline.Show(stopAlert||(!ready && (!connecting||failure!=null||paused) && !restarting && page!=5));
            if(offline.Visibility==Visibility.Visible)
            {
                string message = stopAlert ? "Не надевайте наушники, пока не убедитесь, что сигнал остановлен." :
                    poweredDown ? "Наушники отключены. Положите их в кейс и достаньте, затем нажмите «Подключить»." :
                    paused ? "Управление отключено. Теперь можно открыть JBL Headphones на телефоне." :
                    failure ?? "Подключите JBL WAVE BUDS к компьютеру и достаньте наушники из кейса.";
                string noticeKey=message+connecting;
                if(lastNoticeKey!=noticeKey)
                {
                    lastNoticeKey=noticeKey;
                    offline.Children.Clear();
                    var row=Columns(34,-1,0);
                    Glyphs.Icon(stopAlert?"warning":"bluetooth",22,Orange).Align(HorizontalAlignment.Left).AddTo(row);
                    Txt(message,14,Text,false,true).M(0,0,14).AddTo(row,1);
                    if(stopAlert)ActionButton("Остановить сигнал",()=>{_=StopRing();},null,true,36).AddTo(row,2);
                    else if(connecting)ActionButton("Отменить",CancelSearch,null,false,36).AddTo(row,2);
                    else ActionButton("Подключить",ManualSync,null,false,36).AddTo(row,2);
                    Box(row,"#2B211E",14,"#503326",14).M(0,0,0,16).AddTo(offline);
                }
            }
            paintPage?.Invoke();
        }

        async void BeginConnection()
        {
            if (shuttingDown || paused || connecting || ready || inTest) return;
            connecting=true;poweredDown=false;
            phase="Поиск наушников…";
            var source=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            attempt=source;
            RenderState();
            try
            {
                var found=await Task.Run(()=>Session.Connect(text=>{
                    if(!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(()=>{
                        if(!shuttingDown && connecting && attempt==source)
                        { phase=text; RenderState(); }
                    }));
                },source.Token),source.Token);
                if (shuttingDown || source.IsCancellationRequested || attempt!=source)
                { found.Dispose(); return; }
                link=found;
                found.Changed+=snapshot=>{
                    if(!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(()=>{
                        if(link!=found || shuttingDown) return;
                        buds=found.Snapshot;
                        lastSeen=DateTime.UtcNow;
                        if(!busy) RenderState();
                    }));
                };
                ready=true;
                failure=null;
                buds=found.Snapshot;
                lastSeen=DateTime.UtcNow;
                restarting=false;
                if(awaitingSmart.HasValue)
                {
                    bool ok=buds.Smart==awaitingSmart;
                    Notice(ok?"Режим подтверждён после перезапуска.":"Наушники не подтвердили выбранный режим.",!ok);
                    awaitingSmart=null;
                }
                _=Monitor(found);
                if (needStop) _=StopRing();
            }
            catch(OperationCanceledException) { }
            catch(Exception ex)
            {
                failure=Explain(ex); restarting=false;
                retryAfter=DateTime.UtcNow.AddSeconds(12);
            }
            finally
            {
                if(source==attempt) { connecting=false; attempt=null; }
                source.Dispose();
                if(!shuttingDown) RenderState();
            }
        }

        async Task Monitor(Session watch)
        {
            await watch.Lost;
            if(shuttingDown || link!=watch) return;
            link=null;
            watch.Dispose();
            ready=false;
            buds=new Headset();
            if(ringPending)
            {
                needStop=true;
                ringPending=false;
                Notice("Связь потеряна. Снимите наушники и поместите их в кейс, если сигнал продолжает звучать.",true);
            }
            if(awaitingSmart.HasValue)
            {
                restarting=true; phase="Перезапуск наушников…";
                retryAfter=DateTime.UtcNow.AddSeconds(7);
            }
            else
            {
                failure="Соединение прервалось. Повторю подключение автоматически.";
                retryAfter=DateTime.UtcNow.AddSeconds(3);
            }
            RenderState();
        }

        void Tick()
        {
            if (shuttingDown) return;
            ticks++;
            if(page==0 && WindowState!=WindowState.Minimized) { stereo.Poll(); PaintVolume(); }
            if(!ready && !paused && !connecting && DateTime.UtcNow>=retryAfter) BeginConnection();
            if(ready && !busy && !ringPending && !polling && ticks%45==0) _=Heartbeat();
            if(ringPending) TickSearch();
        }

        async Task Heartbeat()
        {
            var session=link;
            if(session==null) return;
            polling=true;
            try { await Task.Run(()=>session.Read(Feature.Battery,lifetime.Token)); }
            catch (Exception)
            {
                if(session==link && !shuttingDown && (!session.Alive || DateTime.UtcNow.Subtract(lastSeen).TotalSeconds>80))
                    session.Dispose();
            }
            finally { polling=false; }
        }

        void CancelSearch()
        {
            if(!connecting)return;
            paused=true;
            restarting=false;
            attempt?.Cancel();
            RenderState();
        }

        async void ManualSync()
        {
            if(shuttingDown||busy||ringPending) return;
            if(connecting) return;
            if(!ready) { paused=false; restarting=false; BeginConnection(); return; }
            var owned=link;
            if(owned==null) return;
            busy=true; RenderState();
            try
            {
                await Task.Run(()=>owned.Refresh(lifetime.Token));
                if(link==owned)
                {
                    buds=owned.Snapshot;
                    Notice("Данные наушников обновлены.");
                }
            }
            catch(Exception ex)
            {
                Notice(Explain(ex),true);
                if(!owned.Alive) owned.Dispose();
            }
            finally {busy=false; if(!shuttingDown)RenderState();}
        }

        async Task<bool> Change(Feature what, byte[] command, Func<Headset,bool> verified, string success=null)
        {
            if (!CanChange || link==null) return false;
            var owned=link;
            busy=true; RenderState();
            try
            {
                await Task.Run(()=>owned.Set(what,command,verified,lifetime.Token));
                if(owned==link) buds=owned.Snapshot;
                if(success!=null) Notice(success);
                return true;
            }
            catch (Exception ex)
            {
                if(what==Feature.Smart && (owned!=link || !owned.Alive))
                {
                    Notice("После перезапуска проверю режим на наушниках.");
                }
                else { if(what==Feature.Smart) awaitingSmart=null; Notice(Explain(ex),true); }
                return false;
            }
            finally
            {
                if(link==owned) buds=owned.Snapshot;
                busy=false;
                if(!shuttingDown) RenderState();
            }
        }

        async void ChangeSmart(int next)
        {
            if(!CanChange || buds.Smart==next || !buds.Smart.HasValue || link==null) return;
            var original=link;
            awaitingSmart=next;
            bool accepted=await Change(Feature.Smart, Protocol.Smart(next), s=>s.Smart==next);
            if(accepted)
            {
                Notice("Режим выбран. Звук может ненадолго прерваться.");
                await Task.Delay(TimeSpan.FromSeconds(7));
                if(original==link && awaitingSmart==next) awaitingSmart=null;
            }
        }

        async void PauseControls()
        {
            if(busy || ringPending || needStop || shuttingDown) return;
            if(paused) {paused=false; BeginConnection(); return;}
            paused=true;
            restarting=false;
            attempt?.Cancel();
            var old=link;
            link=null; ready=false;
            buds=new Headset();
            RenderState();
            if(old!=null) await Task.Run(()=>old.Close());
        }

        void AskPower()
        {
            if(!CanChange) return;
            Confirm("Выключить наушники?",
                "Воспроизведение остановится. Чтобы снова включить наушники, положите их в кейс и достаньте.",
                "Выключить",PowerDown,"power");
        }
        async void PowerDown()
        {
            var old=link;
            if(!CanChange || old==null) return;
            busy=true; paused=true; RenderState();
            try
            {
                await Task.Run(()=>old.PowerOff(lifetime.Token));
                Notice("Наушники отключились.");
                poweredDown=true;
            }
            catch(Exception ex)
            {
                paused=false;
                if(old.Alive) Notice(Explain(ex),true);
                else Notice("Связь с наушниками прервана.");
            }
            finally
            {
                busy=false;
                if(!shuttingDown) RenderState();
            }
        }

        async void ShutdownRequested(object sender, CancelEventArgs e)
        {
            if(allowClose || inTest) return;
            e.Cancel=true;
            if(shuttingDown) return;
            shuttingDown=true;
            pulse.Stop();
            frame.IsEnabled=false;
            attempt?.Cancel();
            if(ringPending || needStop || buds.FindLeft==true || buds.FindRight==true)
            {
                try { await Task.WhenAny(StopRing(),Task.Delay(4400)); } catch{}
            }
            lifetime.Cancel();
            var old=link; link=null;
            if(old!=null)
            {
                try { await Task.WhenAny(Task.Run(()=>old.Close()),Task.Delay(1300)); } catch {}
                old.Dispose();
            }
            allowClose=true;
            _=Dispatcher.BeginInvoke(new Action(Close));
        }
    }
}

