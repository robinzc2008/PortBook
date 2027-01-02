using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Collections.Generic;

public partial class PortBook {
    readonly TextBlock pageTitle=Line("",21,ink,true),pageInfo=Line("",12,muted);
    Button quickMenu;
    readonly TextBox homeSearch=new TextBox();
    readonly List<Entry> homeMatches=new List<Entry>();
    readonly List<Border> homeRows=new List<Border>();
    int homeIndex;
    FrameworkElement homeField,findButton;
    FrameworkElement HomeField(){
        var grid=new Grid{MaxWidth=440,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=Space(16,0,14)};
        homeSearch.Padding=Space(32,8,32,8);
        AutomationProperties.SetName(homeSearch,"搜索全部资产");
        Add(grid,homeSearch);
        var glass=OverviewIcon("search",muted,15);glass.Margin=Space(10);
        glass.HorizontalAlignment=HorizontalAlignment.Left;glass.IsHitTestVisible=false;Add(grid,glass);
        var prompt=Line("搜索全部资产   Ctrl + F",13,muted);
        prompt.Margin=Space(34,0,5);prompt.IsHitTestVisible=false;Add(grid,prompt);
        var clear=B("×",()=>{homeSearch.Clear();homeSearch.Focus();},"Transparent",muted);
        clear.HorizontalAlignment=HorizontalAlignment.Right;clear.Visibility=Visibility.Collapsed;
        clear.Margin=Space(0,0,4);clear.Padding=Space(8,3,8,3);clear.FontSize=17;
        AutomationProperties.SetName(clear,"清空首页搜索");Add(grid,clear);
        homeSearch.TextChanged+=(s,a)=>{
            bool empty=homeSearch.Text.Length==0;
            clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
            prompt.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            if(!navigating&&filter==Home&&!Locked)Refresh();
        };
        homeSearch.PreviewKeyDown+=(s,a)=>{
            if(Locked||Keyboard.Modifiers!=ModifierKeys.None||homeMatches.Count==0)return;
            if(a.Key==Key.Enter){
                if(!a.IsRepeat)OpenEntry(homeMatches[homeIndex]);
                a.Handled=true;
            }else if(a.Key==Key.Up||a.Key==Key.Down){
                MoveHomeSelection(a.Key==Key.Up?-1:1);a.Handled=true;
            }
        };
        return grid;
    }
    void MoveHomeSelection(int delta){
        if(homeRows.Count==0)return;
        homeRows[homeIndex].Background=Paint("Transparent");
        homeIndex=Math.Max(0,Math.Min(homeRows.Count-1,homeIndex+delta));
        homeRows[homeIndex].Background=Paint("Selected");
        homeRows[homeIndex].BringIntoView();
    }
    bool ShowHomeResults(List<Entry> active){
        homeMatches.Clear();homeRows.Clear();homeIndex=0;
        var words=homeSearch.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return false;
        homeMatches.AddRange(active.Where(e=>words.All(w=>MatchesSearch(e,w))).OrderBy(e=>e.Name));
        var pane=new StackPanel();
        Add(pane,Pair(T("搜索结果   "+homeMatches.Count,16,ink,true),
            SummaryAction("返回概览  Esc",()=>{homeSearch.Clear();homeSearch.Focus();})));
        if(homeMatches.Count==0)Add(pane,T("没找到匹配的资产。试试名称、域名、账号或标签。",14,muted),14);
        else Add(pane,T("↑ ↓ 选择    Enter 查看详情    Esc 返回",12,muted),6);
        foreach(var e in homeMatches){
            var row=Box(ShortcutCard(e),homeRows.Count==0?"Selected":"Transparent",5,8);
            homeRows.Add(row);Add(pane,row,3);
        }
        Add(view,Box(pane));return true;
    }
    FrameworkElement Toolbar(){
        var title=new StackPanel();Add(title,pageTitle);Add(title,pageInfo,2);
        var actions=Row();actions.VerticalAlignment=VerticalAlignment.Center;
        var find=Tile(Symbol("search","搜索   Ctrl + F",muted),FindRecords,"#EDF0F5",10);
        findButton=find;
        find.ToolTip="搜索当前目录，首页搜索全部资产";
        AutomationProperties.SetName(find,"搜索");Add(actions,find);
        quickMenu=Tile(Symbol("bolt","快捷操作",ink),OpenQuickMenu,"#EDF0F5",10);
        quickMenu.ToolTip="快捷操作   Ctrl + K";quickMenu.Margin=Space(9);
        AutomationProperties.SetName(quickMenu,"快捷操作");Add(actions,quickMenu);
        var create=Tile(Symbol("plus","新增资产","White"),NewRecord,green,10);
        create.Margin=Space(9);create.ToolTip="新增记录   Ctrl + N";
        AutomationProperties.SetName(create,"新增资产");Add(actions,create);
        homeField=HomeField();
        var strip=new DockPanel();
        DockPanel.SetDock(title,Dock.Left);
        DockPanel.SetDock(actions,Dock.Right);
        Add(strip,title);Add(strip,actions);Add(strip,homeField);
        strip.Margin=Space(23,11,26,11);
        var bar=Box(strip,"#FCFCFE",0,0);
        bar.BorderThickness=Space(0,0,0,1);bar.BorderBrush=Paint("#E2E5ED");
        return bar;
    }
    ContextMenu BuildQuickMenu(){
        var menu=new ContextMenu{FontFamily=FontFamily,FontSize=14,Background=Paint("Surface"),MinWidth=225,
            PlacementTarget=quickMenu,Placement=PlacementMode.Bottom,VerticalOffset=5};
        Action<string,string,Action> add=(icon,label,action)=>{
            var item=new MenuItem{Header=label,Icon=OverviewIcon(icon,green,15),Padding=Space(9,7,9,7)};
            item.Click+=(s,a)=>{
                try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"PortBook",MessageBoxButton.OK,MessageBoxImage.Warning);}
            };
            menu.Items.Add(item);
        };
        var entry=book.VisibleItems.FirstOrDefault(e=>e.Id==chosen&&!e.Archived);
        if(entry!=null){
            add("star",shortcuts.Starred(entry.Id)?"取消收藏":"加入收藏",()=>StarEntry(entry));
            add("folder","设置分组与标签",()=>Organize(entry));
            add(KindIcon(entry),"编辑当前记录",()=>{if(entry.Account)EditAccount(entry);else Edit(entry);});
            if(entry.Server&&entry.DockerEnabled&&!entry.Hold)add("server","同步 Docker",()=>SyncDocker(entry));
            menu.Items.Add(new Separator());
        }
        add("star","我的收藏",()=>Navigate(Favorites));
        add("clock","最近访问",()=>Navigate(Recent));
        add("key","添加账号",()=>EditAccount(null));
        menu.Items.Add(new Separator());
        add("calendar","导出到期日历",Export);
        add("backup","备份与恢复",BackupDialog);
        add("laptop","让新电脑连服务器",()=>PairDevices());
        add("settings","设置中心",ShowSettings);
        if(desktop!=null)add("bell","查看 "+desktop.Horizon+" 天内到期的资产",()=>Navigate(0,null,null,Slice.Reminder));
        add("lock","锁定到托盘",LockToTray);
        add("lock","锁定并退出",ExitBook);
        return menu;
    }
    void OpenQuickMenu(){
        HidePassword();BuildQuickMenu().IsOpen=true;
    }
}
