using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

public partial class PortBook {
    readonly TextBlock pageTitle=Line("",21,ink,true),pageInfo=Line("",12,muted);
    Button quickMenu;
    FrameworkElement Toolbar(){
        var title=new StackPanel();Add(title,pageTitle);Add(title,pageInfo,2);
        var actions=Row();actions.VerticalAlignment=VerticalAlignment.Center;
        var find=Tile(Symbol("search","搜索   Ctrl + F",muted),FindRecords,"#EDF0F5",10);
        find.ToolTip="搜索当前目录，首页搜索全部资产";
        AutomationProperties.SetName(find,"搜索");Add(actions,find);
        quickMenu=Tile(Symbol("bolt","快捷操作",ink),OpenQuickMenu,"#EDF0F5",10);
        quickMenu.ToolTip="快捷操作   Ctrl + K";quickMenu.Margin=Space(9);
        AutomationProperties.SetName(quickMenu,"快捷操作");Add(actions,quickMenu);
        var create=Tile(Symbol("plus","新增资产","White"),NewRecord,green,10);
        create.Margin=Space(9);create.ToolTip="新增记录   Ctrl + N";
        AutomationProperties.SetName(create,"新增资产");Add(actions,create);
        var strip=Pair(title,actions);strip.Margin=Space(23,11,26,11);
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
