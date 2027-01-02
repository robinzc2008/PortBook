using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

public partial class PortBook {
    internal sealed partial class DesktopPanel {
        internal readonly Window Dialog;
        internal readonly CheckBox keep,start,notify;
        internal readonly ComboBox days;
        internal readonly TextBox time;
        internal readonly Button save,test;
        internal readonly TextBlock hint;
        internal readonly DockPanel Root;
        static CheckBox Switch(string label,bool value,bool enabled){
            return new CheckBox{Content=label,IsChecked=value,IsEnabled=enabled,Foreground=Paint(ink),
                FontWeight=FontWeights.SemiBold,FontSize=14,VerticalAlignment=VerticalAlignment.Center};
        }
        static TextBlock Note(string label){
            var t=T(label,12,muted);t.LineHeight=20;return t;
        }
        internal DesktopPanel(PortBook owner,DesktopOptions value,bool tray,bool automatic,bool canRegister,
            bool unavailable,Action preview,Action<DesktopOptions,bool> commit){
            Dialog=new Window{Title="设置中心 · PortBook",Width=Math.Min(602,SystemParameters.WorkArea.Width),
                Height=Math.Min(678,SystemParameters.WorkArea.Height),MinWidth=Math.Min(430,SystemParameters.WorkArea.Width),
                MinHeight=Math.Min(360,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Paint(pale),FontFamily=owner.FontFamily,ShowInTaskbar=false,UseLayoutRounding=true};
            if(owner.IsVisible)Dialog.Owner=owner;
            Root=new DockPanel{Margin=Space(21,17,21,16)};
            Dialog.Content=Root;
            var head=Pair(T("设置中心",23,ink,true),T("PortBook   /   "+Edition,12,muted));
            head.Margin=Space(2,0,2,14);DockPanel.SetDock(head,Dock.Top);Add(Root,head);
            var bottom=Row();bottom.Margin=Space(0,13);DockPanel.SetDock(bottom,Dock.Bottom);Add(Root,bottom);
            var form=new StackPanel();
            value=value.Copy();value.ProtectApi=owner.book.ProtectedApi;
            BuildTabs(form,value);
            var startup=new StackPanel();
            Add(startup,Symbol("laptop","启动与托盘",green,15));
            start=Switch("登录 Windows 时启动到托盘",automatic,tray&&canRegister&&!unavailable);
            Add(startup,start,15);
            Add(startup,Note(canRegister?"仅对当前 Windows 用户生效。启动时保持锁定，不弹出验证窗口。":
                "已有其他位置的启动项或无权访问，保留原设置。"),5);
            keep=Switch("关闭主窗口时锁定到托盘",value.KeepInTray,tray&&!unavailable);
            Add(startup,keep,13);
            Add(startup,Note("双击托盘图标并通过 Windows Hello 即可重新打开。选择「退出」会停止提醒。"),5);
            Add(form,Box(startup,"White",17,15));
            var pane=new StackPanel();
            test=B("发送测试通知",()=>{preview();hint.Foreground=Paint(muted);hint.Text="已请求系统显示测试通知。未看到时请检查 Windows 通知和勿扰设置。";hint.BringIntoView();},"#E7F0FF",green);
            test.Padding=Space(10,6,10,6);test.Margin=Space();test.IsEnabled=tray;
            Add(pane,Pair(Symbol("bell","到期提醒",green,15),test));
            notify=Switch("每天汇总即将到期的资产",value.Reminders,tray&&!unavailable);
            Add(pane,notify,12);
            var schedule=new Grid();
            schedule.ColumnDefinitions.Add(new ColumnDefinition());
            schedule.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
            schedule.ColumnDefinitions.Add(new ColumnDefinition());
            var range=new StackPanel();var hour=new StackPanel();
            Add(range,T("提醒范围",12,muted,true));
            days=new ComboBox{ItemsSource=DesktopOptions.Horizons.Select(n=>"未来 "+n+" 天（含今天）").ToArray(),
                SelectedIndex=Array.IndexOf(DesktopOptions.Horizons,value.Days)};
            AutomationProperties.SetName(days,"提醒范围");Add(range,days,6);
            Add(hour,T("本地时间  ·  24 小时制",12,muted,true));
            time=new TextBox{Text=(value.Minutes/60).ToString("00")+":"+(value.Minutes%60).ToString("00"),MaxLength=5};
            AutomationProperties.SetName(time,"提醒时间");Add(hour,time,6);
            Add(schedule,range);Grid.SetColumn(hour,2);Add(schedule,hour);
            Add(pane,schedule,14);
            var summary=T("",13,green,true);
            Add(pane,Box(summary,"#EFF5FE",11,10),12);
            Add(pane,Note("仅统计可见且未归档的服务器、证书和 API。后台使用本机加密的日期清单，通知只显示数量。"),10);
            Add(form,Box(pane,"White",17,15),12);
            hint=Note("");Add(form,hint,12);
            Action update=()=>{
                bool enabled=notify.IsChecked==true;
                schedule.IsEnabled=enabled&&notify.IsEnabled;
                int index=days.SelectedIndex;
                if(index<0)return;
                var opt=new DesktopOptions{Days=DesktopOptions.Horizons[index]};
                int count=owner.book.VisibleItems.Count(opt.Matches);
                summary.Text=enabled?"当前有 "+count+" 项符合条件。每天最多提醒一次，无到期项时不打扰。":"提醒已关闭。你仍可在首页查看近期到期。";
            };
            notify.Checked+=(s,a)=>update();notify.Unchecked+=(s,a)=>update();days.SelectionChanged+=(s,a)=>update();update();
            hint.Text=unavailable?"桌面设置无法读取。已保护原文件，暂时无法保存。":!tray?"系统托盘不可用，请重新启动应用。":
                "错过提醒时间时，程序会在当天启动或唤醒后补发。完全退出后不会提醒。";
            save=B("保存设置",()=>{
                var next=value.Copy();
                ReadSecurity(next);
                next.Mode=mode;next.Hue=hue;next.ReduceMotion=reduce.IsChecked==true;
                next.CompactHome=compactHome;
                next.Reminders=notify.IsChecked==true;next.KeepInTray=keep.IsChecked==true;
                if(next.Reminders){
                    DateTime at;
                    if(!DateTime.TryParseExact(time.Text.Trim(),"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out at)){
                        Tab(false);
                        hint.Text="时间请用 24 小时制，例如 09:06。";hint.Foreground=Paint(amber);
                        time.Focus();time.SelectAll();time.BringIntoView();return;
                    }
                    next.Minutes=at.Hour*60+at.Minute;
                    next.Days=DesktopOptions.Horizons[days.SelectedIndex];
                }
                if(owner.Locked||!save.IsEnabled)return;
                bool run=start.IsChecked==true;
                if(value.ReducesProtection(next)){
                    ConfirmReduction(owner,next,run,commit);
                    return;
                }
                commit(next,run);
                if(Dialog.IsVisible)Dialog.DialogResult=true;
            },green,"White");
            save.IsEnabled=!unavailable;
            if(unavailable)save.ToolTip="无法读取桌面设置，已保留原文件。";
            EditorFooter(bottom,save,Dialog);
        }
    }
}
