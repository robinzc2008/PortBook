using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation;

public partial class PortBook {
    static FrameworkElement Brand(){
        var logo=new Grid{Width=33,Height=33};
        var marks=new[]{
            new[]{"M1,5 L13,9 L15,12 V31 L12,28 L1,24 Z","#54D3AF"},
            new[]{"M32,5 L20,9 L18,12 V31 L21,28 L32,24 Z","#B4F7DF"},
            new[]{"M6,0 L16.5,4 L27,0 V4 L16.5,8 L6,4 Z","#F0FFFA"}
        };
        foreach(var mark in marks)logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(mark[0]),Fill=Paint(mark[1])});
        var row=Row();Add(row,logo);
        var title=new StackPanel{Margin=Space(9)};
        Add(title,T("PortBook",21,"White",true));
        Add(title,T("v0.7.1   /   通用版",11,"#ABC5CB"),2);
        Add(row,title);return row;
    }
    static FrameworkElement Symbol(string icon,string label,string color,double size=13){
        var row=Row();Add(row,OverviewIcon(icon,color,15));
        var title=T(label,size,color,true);title.Margin=Space(9);Add(row,title);return row;
    }
    static string KindIcon(Entry e){return e.Server?"server":e.Account?"key":e.Api?"code":"shield";}
    static string KindColor(Entry e){return e.Server?blue:e.Account?purple:e.Api?green:"#9B591B";}
    static string KindTint(Entry e){return e.Server?"#E7F0FD":e.Account?"#F0EBFC":e.Api?"#DFF4ED":"#FEF0DD";}
    static Border KindBadge(Entry e){
        var badge=Box(OverviewIcon(KindIcon(e),KindColor(e),15),KindTint(e),6,7);
        badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=Space(0,0,9);return badge;
    }
    void NavItem(int category,string label,string shape,int count=-1){
        bool on=filter==category;
        string color=on?"#0D3740":"#D9E7EF";
        var item=Symbol(shape,label,color,14);
        var tag=T(count<0?"":count.ToString(),12,on?navy:category==4&&count>0?"#FFD195":"#BDD0DD",true);
        var badge=Box(tag,on?"#A9EFDB":"#243B50",4,7);
        badge.MinWidth=26;tag.TextAlignment=TextAlignment.Center;
        if(count<0)badge.Visibility=Visibility.Collapsed;
        var button=Tile(Pair(item,badge),()=>Navigate(category),on?accent:navy);
        button.Padding=Space(11,4,9,4);button.MinHeight=compactNav?31:38;
        AutomationProperties.SetName(button,label);
        Add(nav,button,3);
    }
    static Button FootAction(string icon,string label,Action action,bool highlight=false){
        var button=Tile(Symbol(icon,label,highlight?"#9AF0D5":"#DFEAF2"),action,highlight?"#18474C":"#20374D");
        button.Padding=Space(11,10,7,10);AutomationProperties.SetName(button,label);return button;
    }
    static Border FormSection(string label,string icon){
        var row=Box(Symbol(icon,label,green,14),"#E0F3ED",11,8);
        return row;
    }
    static FrameworkElement DateField(TextBox input){
        var popup=new Popup{PlacementTarget=input,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
        var calendar=new System.Windows.Controls.Calendar{Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"),FirstDayOfWeek=DayOfWeek.Monday};
        var calendarBody=new StackPanel();
        Add(calendarBody,calendar);
        popup.Child=Box(calendarBody,"White",7,7);
        var choose=B("选日期",()=>{
            DateTime day;
            bool parsed=DateTime.TryParseExact(input.Text.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day);
            calendar.DisplayMode=CalendarMode.Month;
            calendar.SelectedDate=parsed?day:DateTime.Today;
            calendar.DisplayDate=parsed?day:DateTime.Today;
            popup.IsOpen=true;
        },"#DDF4EB",green);
        choose.Margin=Space(8);
        choose.SetBinding(Button.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=input});
        Action apply=()=>{
            if(!popup.IsOpen||!calendar.SelectedDate.HasValue||!input.IsEnabled)return;
            input.Text=calendar.SelectedDate.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            popup.IsOpen=false;input.Focus();
        };
        var actions=Row();
        Add(actions,B("今天",()=>{calendar.SelectedDate=DateTime.Today;calendar.DisplayDate=DateTime.Today;}));
        Add(actions,B("使用所选日期",apply,green,"White"));Add(calendarBody,actions,7);
        calendar.AddHandler(Mouse.MouseUpEvent,new MouseButtonEventHandler((s,a)=>{
            if(a.ChangedButton==MouseButton.Left&&Mouse.Captured is CalendarItem)Mouse.Capture(null);
        }),true);
        popup.Opened+=(s,a)=>calendar.Focus();
        calendar.PreviewKeyDown+=(s,a)=>{
            if(a.Key==Key.Escape){popup.IsOpen=false;input.Focus();a.Handled=true;}
            else if(a.Key==Key.Enter&&calendar.DisplayMode==CalendarMode.Month){apply();a.Handled=true;}
        };
        input.Unloaded+=(s,a)=>popup.IsOpen=false;
        return Pair(input,choose);
    }
    static void EditorFooter(StackPanel bottom,Button save,Window dialog){
        bottom.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=B("取消",dialog.Close);cancel.IsCancel=true;
        var shortcut=T("Ctrl + S 保存",12,muted);
        shortcut.Margin=Space(0,0,14);Add(bottom,shortcut);
        Add(bottom,cancel);save.Margin=new Thickness(0);save.MinWidth=110;Add(bottom,save);
        save.ToolTip="保存  Ctrl + S";
        dialog.PreviewKeyDown+=(s,a)=>{
            if(a.Key!=Key.S||Keyboard.Modifiers!=ModifierKeys.Control||!save.IsEnabled||a.IsRepeat)return;
            a.Handled=true;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
    }
    void NewRecord(){
        if(filter==Accounts)EditAccount(null);
        else Edit(null);
    }
    void SelectResult(int delta){
        if(filter==Home||list.Children.Count==0)return;
        var rows=list.Children.OfType<Button>().ToList();
        int index=rows.FindIndex(x=>(string)x.Tag==chosen);
        int at=Math.Min(rows.Count-1,Math.Max(0,index+delta));
        if(index!=at){
            chosen=(string)rows[at].Tag;Refresh();
            RevealSelection();
        }
    }
    void SearchKeys(object sender,KeyEventArgs a){
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        if(a.Key==Key.Up||a.Key==Key.Down){
            SelectResult(a.Key==Key.Up?-1:1);a.Handled=true;
        }
    }
    void RevealSelection(){
        if(!IsLoaded||filter==Home||chosen==null)return;
        var selected=list.Children.OfType<Button>().FirstOrDefault(b=>(string)b.Tag==chosen);
        if(selected!=null)selected.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            new Action(()=>{if(selected.IsVisible&&(string)selected.Tag==chosen)selected.BringIntoView();}));
    }
    static void DetailTitle(Panel destination,Entry e,FrameworkElement actions){
        var name=new DockPanel();Add(name,KindBadge(e));Add(name,T(e.Name,22,ink,true));
        var heading=Pair(name,actions);
        actions.VerticalAlignment=VerticalAlignment.Center;
        heading.SizeChanged+=(s,a)=>{
            bool narrow=actions is StackPanel&&heading.ActualWidth<480;
            DockPanel.SetDock(actions,narrow?Dock.Bottom:Dock.Right);
            actions.Margin=Space(0,narrow?10:0);
        };
        Add(destination,heading,8);
    }
}
