using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

public partial class PortBook {
    static bool Covered(Window dialog){
        var owner=dialog.Owner as PortBook;
        return owner!=null&&owner.Locked;
    }
    internal sealed partial class DesktopHost {
        sealed class CoveredWindow {
            internal Window Target;
            internal object Original;
            internal Button Resume;
            internal TextBlock Notice;
        }
        List<CoveredWindow> shield;
        bool listening,verifying;
        readonly Stopwatch idleClock=new Stopwatch();
        readonly DispatcherTimer idleTimer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromSeconds(1)};
        void StartProtection(){
            Unsubscribe();
            if(window==null)return;
            if(Policy.IdleLock){
                idleClock.Restart();
                idleTimer.Tick+=IdleTick;
                idleTimer.Start();
                InputManager.Current.PreProcessInput+=Input;
            }
            if(Policy.SessionLock){
                try{
                    listening=true;
                    SystemEvents.SessionSwitch+=SessionChanged;
                    SystemEvents.PowerModeChanged+=PowerChanged;
                }catch(Exception){window.status.Text="无法订阅 Windows 锁屏事件，请主动锁定。";}
            }
        }
        void Unsubscribe(){
            idleClock.Reset();idleTimer.Stop();idleTimer.Tick-=IdleTick;
            InputManager.Current.PreProcessInput-=Input;
            if(listening){
                SystemEvents.SessionSwitch-=SessionChanged;
                SystemEvents.PowerModeChanged-=PowerChanged;
                listening=false;
            }
        }
        void StopProtection(){
            Unsubscribe();clipboard.Clear();
        }
        void Input(object sender,PreProcessInputEventArgs args){
            if(Locked||window==null)return;
            var e=args.StagingItem.Input;
            if(e is KeyEventArgs||e is MouseButtonEventArgs||e is MouseWheelEventArgs||
               e is TouchEventArgs||e is StylusEventArgs){
                if(DueToLock(idleClock.Elapsed)){args.Cancel();Cover();return;}
                idleClock.Restart();
            }
        }
        internal bool DueToLock(TimeSpan elapsed){
            return Policy.IdleLock&&elapsed>=TimeSpan.FromMinutes(Policy.IdleMinutes);
        }
        void IdleTick(object sender,EventArgs args){
            if(!Locked&&DueToLock(idleClock.Elapsed))Cover();
        }
        void SessionChanged(object sender,SessionSwitchEventArgs args){
            switch(args.Reason){
                case SessionSwitchReason.SessionLock:
                case SessionSwitchReason.ConsoleDisconnect:
                case SessionSwitchReason.RemoteDisconnect:RequestCover();break;
            }
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs args){
            if(args.Mode==PowerModes.Suspend||args.Mode==PowerModes.Resume)RequestCover();
        }
        void RequestCover(){
            if(!app.Dispatcher.HasShutdownStarted)
                app.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
                    if(!exiting&&Policy.SessionLock)Cover();
                }));
        }
        void PreventClose(object sender,CancelEventArgs args){if(!exiting)args.Cancel=true;}
        void Cover(){
            if(window==null||exiting||window.retired)return;
            window.sessionRevision++;
            if(Locked)return;
            shield=new List<CoveredWindow>();
            window.HidePassword();clipboard.Clear();
            idleClock.Stop();
            Keyboard.ClearFocus();
            Mouse.Capture(null);
            var popups=PresentationSource.CurrentSources.OfType<PresentationSource>()
                .Where(p=>p.Dispatcher==app.Dispatcher&&!p.IsDisposed).Select(p=>p.RootVisual)
                .OfType<FrameworkElement>().Select(root=>root.Parent).OfType<Popup>().ToArray();
            // Leave modal dispatchers and draft inputs alive. Only the lock view stays attached.
            CoverWindow(window);
            foreach(var popup in popups)popup.IsOpen=false;
            if(icon!=null)icon.Text="PortBook · 已锁定";
        }
        void CoverWindow(Window target){
            var record=new CoveredWindow{Target=target,Original=target.Content};
            shield.Add(record);
            var body=new StackPanel{MaxWidth=335,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18)};
            var badge=Box(OverviewIcon("lock",green,26),"Selected",16,18);
            badge.HorizontalAlignment=HorizontalAlignment.Center;Add(body,badge);
            var title=T("PortBook 已锁定",22,ink,true);title.TextAlignment=TextAlignment.Center;Add(body,title,16);
            record.Notice=T("验证后继续，未保存的编辑仍保留。",13,muted);
            record.Notice.TextAlignment=TextAlignment.Center;Add(body,record.Notice,8);
            record.Resume=B("使用 Windows Hello 解锁",()=>Resume(record),green,"White");
            record.Resume.HorizontalAlignment=HorizontalAlignment.Center;
            Add(body,record.Resume,18);
            if(target==window&&window.OwnedWindows.Count==0){
                var quit=B("完全退出",Exit,"Transparent",muted);
                quit.HorizontalAlignment=HorizontalAlignment.Center;
                Add(body,quit,6);
            }
            target.Closing+=PreventClose;
            var cover=Scroll(body);cover.Background=Paint(pale);
            cover.VerticalContentAlignment=VerticalAlignment.Center;
            target.Content=cover;
            if(target.IsActive)record.Resume.Focus();
            foreach(Window child in target.OwnedWindows.Cast<Window>().ToArray())CoverWindow(child);
        }
        void FocusShield(){
            if(!Locked)return;
            var top=shield.Last().Target;
            if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
            if(top.WindowState==WindowState.Minimized)top.WindowState=WindowState.Normal;
            top.Activate();shield.Last().Resume.Focus();
        }
        async void Resume(CoveredWindow source){
            if(!Locked||verifying||!shield.Contains(source))return;
            verifying=true;
            var revision=window.sessionRevision;
            foreach(var item in shield)item.Resume.IsEnabled=false;
            bool verified=false;
            try{verified=await Hello.Verify(source.Target,"继续使用 PortBook 本机账簿");}
            catch(Exception){verified=false;}
            finally{verifying=false;}
            FinishResume(verified,revision);
        }
        void FinishResume(bool verified,int revision){
            if(window==null||!Locked||exiting)return;
            if(!verified||window.sessionRevision!=revision){
                foreach(var item in shield){
                    item.Notice.Text="验证未完成，账簿仍锁定。请重试。";
                    item.Resume.IsEnabled=true;
                }
                return;
            }
            foreach(var item in shield){
                item.Target.Closing-=PreventClose;
                item.Target.Content=item.Original;
            }
            shield=null;
            if(icon!=null)icon.Text="PortBook";
            if(Policy.IdleLock)idleClock.Restart();
            window.RefreshDate();
        }
    }
}
