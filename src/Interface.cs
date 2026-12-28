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
    static readonly string Edition="v"+typeof(PortBook).Assembly.GetName().Version.ToString(3);
    static FrameworkElement Brand(bool light=false){
        var logo=new Grid{Width=33,Height=33};
        var marks=new[]{
            new[]{"M9,0 H24 Q33,0 33,9 V24 Q33,33 24,33 H9 Q0,33 0,24 V9 Q0,0 9,0 Z","#1876F0"},
            new[]{"M5,8 Q11,8 15.5,11 V26 Q11,23 5,23 Z","#B7DFFF"},
            new[]{"M28,8 Q22,8 17.5,11 V26 Q22,23 28,23 Z","#FFFFFF"}
        };
        foreach(var mark in marks)logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(mark[0]),Fill=Paint(mark[1])});
        var row=Row();Add(row,logo);
        var title=new StackPanel{Margin=Space(9)};
        Add(title,T("PortBook",19,light?ink:"White",true));
        Add(title,T(Edition+"   /   通用版",11,light?muted:"#BCD1EB"),2);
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
        string color=on?"White":ink;
        var item=Row();
        Add(item,OverviewIcon(shape,on?"White":category==Favorites?"#AB6900":category==4?"#BF5225":green,16));
        var text=T(label,14,color,on);text.Margin=Space(10);Add(item,text);
        var tag=T(count<0?"":count.ToString(),12,on?"White":category==4&&count>0?amber:muted,true);
        var badge=Box(tag,on?"#33FFFFFF":"Transparent",3,8);
        badge.MinWidth=26;tag.TextAlignment=TextAlignment.Center;
        if(count<0)badge.Visibility=Visibility.Collapsed;
        var button=Tile(Pair(item,badge),()=>Navigate(category),on?green:"Transparent");
        button.Padding=Space(11,3,8,3);button.MinHeight=compactNav?28:35;
        AutomationProperties.SetName(button,label);
        Add(nav,button,2);
    }
    static Button FootAction(string icon,string label,Action action,bool highlight=false){
        var button=Tile(Symbol(icon,label,highlight?green:muted),action,highlight?"#D9E6FB":"Transparent");
        button.Padding=Space(11,7,7,7);AutomationProperties.SetName(button,label);return button;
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
        var cancel=B("取消",dialog.Close);
        dialog.KeyDown+=(s,a)=>{
            if(Covered(dialog))return;
            if(a.Key==Key.Escape&&!a.IsRepeat){a.Handled=true;dialog.Close();}
        };
        var shortcut=T("Ctrl + S 保存",12,muted);
        shortcut.Margin=Space(0,0,14);Add(bottom,shortcut);
        Add(bottom,cancel);save.Margin=new Thickness(0);save.MinWidth=110;Add(bottom,save);
        save.ToolTip="保存  Ctrl + S";
        dialog.PreviewKeyDown+=(s,a)=>{
            if(Covered(dialog))return;
            if(a.Key!=Key.S||Keyboard.Modifiers!=ModifierKeys.Control||!save.IsEnabled||a.IsRepeat)return;
            a.Handled=true;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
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
        if(a.Key==Key.Enter&&chosen!=null){
            var entry=book.Items.FirstOrDefault(e=>e.Id==chosen);
            if(entry!=null&&!a.IsRepeat){SelectEntry(entry);search.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));}
            a.Handled=true;
        }else if(a.Key==Key.Up||a.Key==Key.Down){
            SelectResult(a.Key==Key.Up?-1:1);a.Handled=true;
        }
    }
    void RevealSelection(){
        if(!IsLoaded||filter==Home||chosen==null)return;
        var selected=list.Children.OfType<Button>().FirstOrDefault(b=>(string)b.Tag==chosen);
        if(selected!=null)selected.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            new Action(()=>{if(selected.IsVisible&&(string)selected.Tag==chosen)selected.BringIntoView();}));
    }
    void DetailTitle(Panel destination,Entry e,FrameworkElement actions){
        var name=new DockPanel();Add(name,KindBadge(e));
        if(!e.Archived)Add(name,StarButton(e));
        Add(name,T(e.Name,22,ink,true));
        var heading=Pair(name,actions);
        actions.VerticalAlignment=VerticalAlignment.Center;
        heading.SizeChanged+=(s,a)=>{
            bool narrow=heading.ActualWidth<540;
            DockPanel.SetDock(actions,narrow?Dock.Bottom:Dock.Right);
            actions.Margin=Space(0,narrow?10:0);
        };
        Add(destination,heading,8);
        LabelRow(destination,e);
    }
}
