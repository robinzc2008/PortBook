using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

public partial class PortBook {
    DesktopHost desktop;
    bool retired;
    void ExitBook(){
        if(desktop!=null)desktop.Exit();
        else Close();
    }
    void LockToTray(){
        if(desktop!=null)desktop.Park();
    }
    void ShowSettings(){
        HidePassword();
        if(desktop!=null)desktop.Settings();
    }
    internal sealed partial class DesktopHost : IDisposable {
        const string WakeName=@"Local\PortBookCommunityOpen";
        readonly Application app;
        readonly string path;
        readonly DesktopStore store;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        readonly EventWaitHandle wake;
        readonly RegisteredWaitHandle listener;
        Forms.NotifyIcon icon;
        Forms.ContextMenuStrip menu;
        Drawing.Icon picture;
        PortBook window;
        bool opening,exiting,parking,previewNotice,paused;
        internal DesktopHost(Application application,string ledger,string wakeName=null){
            app=application;path=ledger;store=new DesktopStore(path);
            wake=new EventWaitHandle(false,EventResetMode.AutoReset,wakeName??WakeName);
            listener=ThreadPool.RegisterWaitForSingleObject(wake,(s,t)=>Post(()=>Open(false)),null,Timeout.Infinite,false);
            timer.Tick+=(s,a)=>Tick();
        }
        internal static void Wake(){
            try{using(var evt=EventWaitHandle.OpenExisting(WakeName))evt.Set();}
            catch(WaitHandleCannotBeOpenedException){MessageBox.Show("PortBook 已打开，请从任务栏切换。");}
        }
        void Post(Action action){
            if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(()=>{if(!exiting)action();}));
        }
        internal void Start(bool background){
            Appearance.Apply(store.Current);
            parked=background;
            app.SessionEnding+=(s,a)=>exiting=true;
            try{
                picture=Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if(picture==null)throw new InvalidOperationException();
                menu=new Forms.ContextMenuStrip();
                menu.Items.Add("打开 PortBook",null,(s,a)=>Post(()=>Open(false)));
                var park=menu.Items.Add("锁定到托盘",null,(s,a)=>Post(Park));
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("完全退出",null,(s,a)=>Post(Exit));
                menu.Opening+=(s,a)=>park.Enabled=window!=null&&!opening;
                icon=new Forms.NotifyIcon{Icon=picture,Text="PortBook · 已锁定",ContextMenuStrip=menu};
                icon.MouseDoubleClick+=(s,a)=>{if(a.Button==Forms.MouseButtons.Left)Post(()=>Open(false));};
                icon.BalloonTipClicked+=(s,a)=>Post(()=>Open(!previewNotice));
                icon.Visible=true;
            }catch(Exception){
                DisposeTray();
                if(background)return;
            }
            timer.Start();
            app.Dispatcher.BeginInvoke(new Action(()=>{
                if(background)Tick();
                else Open(false);
            }));
            app.Run();
        }
        void Open(bool due){
            if(opening||exiting)return;
            if(window!=null){
                if(shield!=null){FocusShield();return;}
                ActivateCurrent();
                if(due&&!Busy())window.Navigate(0,null,null,Slice.Reminder);
                return;
            }
            opening=true;
            try{
                Appearance.FollowSystem();
                if(!Unlock()){
                    if(!parked)ExitAfterGate();
                    return;
                }
                var book=new Book(path);
                book.Load();
                Attach(new PortBook(book),due);
            }catch(Exception ex){
                MessageBox.Show("无法打开本机账簿，错误码 "+ex.HResult.ToString("X8"),"PortBook");
                ExitAfterGate();
            }finally{opening=false;}
        }
        void Attach(PortBook next,bool due){
            window=next;next.desktop=this;
            next.SetCompactHome(store.Current.CompactHome);
            app.MainWindow=next;
            next.Closing+=(s,a)=>{
                if(exiting||parking){clipboard.Clear();return;}
                if(Locked){a.Cancel=true;return;}
                if(Busy()){a.Cancel=true;ActivateCurrent();return;}
                clipboard.Clear();
                if(icon!=null&&store.Current.KeepInTray)parked=true;
                else exiting=true;
            };
            next.Closed+=(s,a)=>{
                StopProtection();
                next.retired=true;
                next.book.Changed-=BookChanged;
                next.desktop=null;
                window=null;
                app.MainWindow=null;
                if(icon!=null)icon.Text="PortBook · 已锁定";
                if(exiting)app.Shutdown();
            };
            if(next.GuidePending)next.ContentRendered+=next.FirstGuide;
            if(due)next.Navigate(0,null,null,Slice.Reminder);
            StartProtection();
            next.Show();
            if(icon!=null)icon.Text="PortBook";
            if(store.Unavailable)next.status.Text="桌面设置无法读取，原文件已保留。";
            if(icon==null)next.status.Text="系统托盘不可用，后台功能已停用。";
            next.book.Changed+=BookChanged;
            BookChanged();
        }
        bool parked;
        void ExitAfterGate(){exiting=true;app.Shutdown();}
        void ActivateCurrent(){
            if(window==null)return;
            if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
            var active=window.OwnedWindows.OfType<Window>().LastOrDefault(w=>w.IsVisible)??window;
            active.Activate();
        }
        bool Busy(){
            return window!=null&&(window.OwnedWindows.Count!=0||!window.IsEnabled);
        }
        internal void Park(){
            if(window==null||opening||exiting)return;
            if(shield!=null){FocusShield();return;}
            if(icon==null){window.status.Text="无法使用系统托盘，请选择锁定并退出。";return;}
            if(Busy()){ActivateCurrent();return;}
            parked=true;parking=true;
            try{window.Close();}finally{parking=false;}
        }
        internal void Exit(){
            if(opening||exiting)return;
            if(Locked&&Busy()){FocusShield();return;}
            if(Busy()){ActivateCurrent();return;}
            exiting=true;
            if(window!=null)window.Close();else app.Shutdown();
        }
        void BookChanged(){
            if(window==null||store.Unavailable)return;
            try{store.UpdateDates(window.book);paused=false;}
            catch(Exception){paused=true;window.status.Text="到期提醒更新失败，已暂停提醒。请检查数据目录。";}
            Tick();
        }
        void Tick(){
            Appearance.FollowSystem();
            if(icon==null||paused||exiting||store.Unavailable)return;
            try{store.Notify(DateTime.Now,note=>Balloon(note,false));}
            catch(Exception){if(window!=null)window.status.Text="无法发送或记录提醒，请检查系统通知与目录权限。";}
        }
        void Balloon(string note,bool test){
            if(icon==null)throw new InvalidOperationException("系统托盘不可用。");
            previewNotice=test;
            icon.ShowBalloonTip(6000,test?"PortBook · 通知测试":"PortBook · 到期提醒",note,Forms.ToolTipIcon.Info);
        }
        internal int Horizon {get{return store.Current.Days;}}
        internal void Settings(){
            if(window==null||Busy()||Locked)return;
            var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
            var command=StartupOption.Command(exe);
            string original=null;
            bool startupOK=true;
            try{original=StartupOption.Read();startupOK=original==null||original==command;}
            catch(Exception){startupOK=false;}
            bool originalProtection=window.book.ProtectedApi;
            var panel=new DesktopPanel(window,store.Current,icon!=null,original==command,startupOK,store.Unavailable,
                ()=>Balloon("测试成功。正式提醒只显示到期数量。",true),(options,startup)=>{
                    string updated=startupOK&&icon!=null?(startup?command:null):original;
                    options.LastSent=store.Current.LastSent;
                    options.Snapshot(window.book);
                    StartupOption.Change(original,updated);
                    try{SavePreferences(store,window.book,options);}
                    catch{
                        StartupOption.Change(updated,original);
                        throw;
                    }
                    paused=false;
                });
            try{
                if(panel.Dialog.ShowDialog()==true){
                    window.SetCompactHome(store.Current.CompactHome);
                    if(window.book.ProtectedApi!=originalProtection){window.Refresh();window.RevealSelection();}
                    window.status.Text="已保存设置。";
                    StartProtection();
                    Tick();
                }
            }finally{Appearance.Apply(store.Current);}
        }
        void DisposeTray(){
            if(icon!=null){icon.Visible=false;icon.Dispose();icon=null;}
            if(menu!=null){menu.Dispose();menu=null;}
            if(picture!=null){picture.Dispose();picture=null;}
        }
        public void Dispose(){
            exiting=true;timer.Stop();StopProtection();
            listener.Unregister(null);wake.Dispose();DisposeTray();
        }
    }
}
