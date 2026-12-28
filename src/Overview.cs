using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Controls.Primitives;

public partial class PortBook {
    const string coral="#B34532",blue="#3263AE",purple="#7352AF";
    DateTime overviewDay;
    int horizon=30,offset;
    bool yearly,showFees;
    static FrameworkElement OverviewIcon(string name,string color,double size){
        string shape;
        switch(name){
            case "sun":shape="M12,7 A5,5 0 1 1 11.99,7 M12,1 V3 M12,21 V23 M1,12 H3 M21,12 H23 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4";break;
            case "moon":shape="M20,16 A10,10 0 1 1 9,2 Q7,17 20,16 Z";break;
            case "auto":shape="M12,2 A10,10 0 1 1 11.99,2 M12,2 V22 M16,5 V19 M19,8 V16";break;
            case "palette":shape="M12,2 A10,10 0 0 0 12,22 Q15,22 14,19 Q12,15 17,15 Q22,16 22,11 Q22,3 12,2 Z M7,10 H8 M12,7 H13 M17,10 H18 M7,15 H8";break;
            case "settings":shape="M3,6 H9 M15,6 H21 M3,18 H5 M11,18 H21 M12,3 A3,3 0 1 1 11.99,3 M8,15 A3,3 0 1 1 7.99,15";break;
            case "bell":shape="M3,17 H21 L19,14 V10 Q19,3 12,3 Q5,3 5,10 V14 Z M10,20 Q12,23 14,20";break;
            case "folder":shape="M2,7 Q2,4 5,4 H9 L12,7 H19 Q22,7 22,10 V17 Q22,20 19,20 H5 Q2,20 2,17 Z M2,10 H22";break;
            case "tag":shape="M3,4 H12 L22,14 L14,22 L3,11 Z M8,7 A1.3,1.3 0 1 1 7.99,7";break;
            case "sort":shape="M3,5 H15 M3,11 H12 M3,17 H9 M18,4 V20 M14,16 L18,20 L22,16";break;
            case "starred":
            case "star":shape="M12,2 L15.1,8.4 L22.2,9.3 L17,14.3 L18.3,21.5 L12,18 L5.7,21.5 L7,14.3 L1.8,9.3 L8.9,8.4 Z";break;
            case "terminal":shape="M5,4 H19 Q22,4 22,7 V17 Q22,20 19,20 H5 Q2,20 2,17 V7 Q2,4 5,4 Z M6,9 L9,12 L6,15 M12,15 H17";break;
            case "external":shape="M19,12 V18 Q19,21 16,21 H6 Q3,21 3,18 V8 Q3,5 6,5 H12 M14,3 H21 V10 M21,3 L10,14";break;
            case "arrow":shape="M6,3 L15,12 L6,21";break;
            case "plus":shape="M12,3 V21 M3,12 H21";break;
            case "bolt":shape="M14,2 L4,14 H11 L10,22 L20,10 H13 Z";break;
            case "backup":shape="M3,3 H16 L21,8 V21 H3 Z M7,3 V9 H15 V3 M7,21 V14 H17 V21";break;
            case "layers":shape="M2,7 L12,2 L22,7 L12,12 Z M2,12 L12,17 L22,12 M2,17 L12,22 L22,17";break;
            case "shield":shape="M12,2 L21,5 V11 Q21,18 12,22 Q3,18 3,11 V5 Z M8,12 L11,15 L16,9";break;
            case "code":shape="M7,6 L2,12 L7,18 M17,6 L22,12 L17,18 M14,3 L10,21";break;
            case "archive":shape="M2,3 H22 V8 H2 Z M4,8 V21 H20 V8 M9,12 H15";break;
            case "laptop":shape="M4,4 H20 V16 H4 Z M4,16 L1,20 H23 L20,16 M10,10 H14 M12,8 V12";break;
            case "lock":shape="M4,10 H20 V22 H4 Z M7,10 V7 A5,5 0 0 1 17,7 V10 M12,15 V17";break;
            case "grid":shape="M4,2 H8 Q10,2 10,4 V8 Q10,10 8,10 H4 Q2,10 2,8 V4 Q2,2 4,2 Z M16,2 H20 Q22,2 22,4 V8 Q22,10 20,10 H16 Q14,10 14,8 V4 Q14,2 16,2 Z M4,14 H8 Q10,14 10,16 V20 Q10,22 8,22 H4 Q2,22 2,20 V16 Q2,14 4,14 Z M16,14 H20 Q22,14 22,16 V20 Q22,22 20,22 H16 Q14,22 14,20 V16 Q14,14 16,14 Z";break;
            case "server":shape="M5,3 H19 Q22,3 22,6 V7 Q22,10 19,10 H5 Q2,10 2,7 V6 Q2,3 5,3 Z M5,14 H19 Q22,14 22,17 V18 Q22,21 19,21 H5 Q2,21 2,18 V17 Q2,14 5,14 Z M6,6.5 H7 M6,17.5 H7";break;
            case "clock":shape="M12,2 A10,10 0 1 1 11.99,2 M12,6 V12 L16,14";break;
            case "alert":shape="M12,2 L23,21 H1 Z M12,9 V13 M12,17 V17.3";break;
            case "key":shape="M10,13 A6,6 0 1 1 13,16 L7,22 H2 V17 L4,15 H7 V13 Z M17,7 L17.5,7.5";break;
            case "search":shape="M18,10 A8,8 0 1 1 2,10 A8,8 0 0 1 18,10 M16,16 L22,22";break;
            case "calendar":shape="M3,5 H21 V21 H3 Z M7,2 V7 M17,2 V7 M3,10 H21 M8,15 H10 M14,15 H16";break;
            default:shape="M2,5 H22 V20 H2 Z M2,10 H22 M6,15 H10";break;
        }
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Stroke=Paint(color),StrokeThickness=size<17?1.45:1.75,
            Fill=name=="starred"?Paint(color):null,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
    }
    void FindRecords(){
        HidePassword();if(filter==Home)Navigate(0);
        search.Focus();search.SelectAll();
    }
    static Button Tile(UIElement content,Action run,string background="White",double padding=0){
        var button=B(content,run,background);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Margin=new Thickness(0);button.Padding=new Thickness(padding);
        return button;
    }
    static TextBlock Line(string label,double size,string color,bool bold=false){
        var t=T(label,size,color,bold);
        t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=label;
        return t;
    }
    static Button Toggle(string label,bool selected,Action action){
        var b=B(label,action,selected?"#E0EEFF":"#F4F5F8",selected?green:muted);
        b.Padding=Space(10,6,10,6);b.Margin=Space(4);
        return b;
    }
    static FrameworkElement Metric(string title,int n,string note,string icon,string color,string tint,Action open){
        var stack=new StackPanel();
        bool total=icon=="grid";
        var head=new DockPanel();
        var badge=Box(OverviewIcon(icon,total?"White":color,16),total?"#35FFFFFF":tint,7,9);
        badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=Space(0,0,8);
        Add(head,badge);Add(head,T(title,13,total?"White":ink,true));
        Add(stack,Pair(head,T(n.ToString(),27,total?"White":n==0?ink:color,true)),1);
        Add(stack,Line(note,12,total?"#ECF5FF":muted),9);
        var tile=Tile(stack,open,"White",14);tile.ToolTip="查看"+title;
        if(total)tile.Background=Appearance.Gradient();
        return tile;
    }
    static FrameworkElement TwoColumns(UIElement main,UIElement side){
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.32,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(main);Grid.SetColumn(side,2);grid.Children.Add(side);
        return grid;
    }
    static DockPanel TitleRow(string text,string icon,UIElement tools){
        var title=Row();Add(title,OverviewIcon(icon,green,17));
        var label=T(text,16,ink,true);label.Margin=Space(9);Add(title,label);
        return Pair(title,tools);
    }
    void Overview(){
        if(overviewDay!=DateTime.Today)offset=0;
        overviewDay=DateTime.Today;
        var active=book.VisibleItems.Where(e=>!e.Archived).ToList();
        var servers=active.Where(e=>e.Server).ToList();
        if(active.Count==0){
            if(book.Items.Count==0){Welcome();return;}
            var empty=new StackPanel();
            Add(empty,T("当前没有可显示的资产",18,ink,true));
            if(book.Items.Any(e=>e.Archived&&(book.CertificatesEnabled||e.Kind!="证书")))
                Add(empty,B("查看已归档记录",()=>Navigate(5)),12);
            if(!book.CertificatesEnabled&&book.Items.Any(e=>e.Kind=="证书"))
                Add(empty,T("勾选左下方的「显示网站证书」即可查看证书。",13,muted),12);
            Add(view,Box(empty),20);return;
        }
        var metrics=new UniformGrid{Columns=4};
        int accounts=active.Count(e=>e.Account),soon=active.Count(e=>InSlice(e,Slice.Soon));
        var tiles=new[]{
            Metric("全部资产",active.Count,CountNote(),"grid",green,"#DDF4EB",()=>Navigate(0)),
            Metric("服务器",servers.Count,"查看连接与续费","server",blue,"#E6EFFF",()=>Navigate(1)),
            Metric("账号密码",accounts,"待补密码 "+active.Count(e=>InSlice(e,Slice.Missing))+" 条","key",purple,"#EFE9FC",()=>Navigate(Accounts)),
            Metric("30 天内到期",soon,"今天到期 "+active.Count(e=>!e.Account&&e.Days==0)+" 条","clock",amber,"#FFF0DC",()=>Navigate(0,null,null,Slice.Soon))
        };
        for(int i=0;i<tiles.Length;i++){tiles[i].Margin=Space(i==0?0:6,0,i==3?0:6);Add(metrics,tiles[i]);}
        Add(view,metrics);
        AddShelf();
        var right=new StackPanel();
        var tasks=new StackPanel();
        Add(tasks,TitleRow("待处理","alert",SummaryAction("查看全部",()=>Navigate(4))));
        var queue=new StackPanel();
        var reasons=new[]{Slice.Expired,Slice.Held,Slice.CertWarning,Slice.Soon,Slice.Unknown};
        foreach(var part in reasons){
            var condition=part;
            int count=active.Count(e=>InSlice(e,condition));
            if(count==0)continue;
            bool urgent=condition==Slice.Expired||condition==Slice.Held||condition==Slice.CertWarning;
            var badge=Box(T(count+"  →",13,urgent?coral:green,true),urgent?"#FCEAE5":"#EAF2FF",6,6);
            var item=Tile(Pair(T(Caption(condition),13,ink,true),badge),()=>Navigate(4,null,null,condition));
            Add(queue,item,6);
        }
        if(queue.Children.Count==0)Add(queue,T("目前没有到期提醒或异常记录。",13,green,true),10);
        if(active.Any(e=>e.Attention&&reasons.Count(part=>InSlice(e,part))>1))
            Add(queue,T("同一资产可能有多项提醒，查看全部时按资产去重。",12,muted),8);
        Add(tasks,queue,5);
        Add(right,Box(tasks));
        GroupOverview(right,active);
        var fees=new StackPanel();
        Action updateFees=null;
        updateFees=()=>{fees.Children.Clear();Costs(fees,servers,updateFees);};
        updateFees();Add(right,Box(fees),14);
        var timeline=new StackPanel();
        Action update=null;update=()=>{timeline.Children.Clear();Timeline(timeline,active,update);};
        update();
        var leftPanel=new StackPanel();
        Add(leftPanel,Box(timeline));
        if(servers.Count>0){
            var links=new StackPanel();
            Add(links,TitleRow("服务器速览","server",SummaryAction("查看全部",()=>Navigate(1))));
            foreach(var server in servers.OrderBy(e=>e.Days).Take(3)){
                var entry=server;
                var row=Pair(Line(ServerLabel(entry),13,ink,true),T(entry.TimeLabel,12,Color(entry),true));
                var summaryLine=new StackPanel();Add(summaryLine,row);
                Add(summaryLine,Line(Show(entry.Provider,"未填服务商")+"   ·   "+Show(entry.Role,"未填用途"),12,muted),3);
                Add(links,Tile(summaryLine,()=>OpenEntry(entry),"#F3F7F9",10),9);
            }
            Add(leftPanel,Box(links),14);
        }
        Add(view,TwoColumns(leftPanel,right),14);
    }
    static List<Entry> TimelineItems(IEnumerable<Entry> source,int days){
        return source.Where(e=>!e.Archived&&!e.Account&&e.Days>=0&&e.Days<int.MaxValue&&
            (days==0||e.Days<=days)).OrderBy(e=>e.Days).ThenBy(e=>e.Name).ToList();
    }
    void Timeline(StackPanel pane,List<Entry> active,Action rebuild){
        var controls=Row();
        foreach(int days in new[]{30,90,0}){
            int span=days;
            Add(controls,Toggle(days==0?"全部":days+" 天",days==horizon,()=>{horizon=span;offset=0;rebuild();}));
        }
        Add(pane,TitleRow("到期时间轴","calendar",controls));
        var rows=TimelineItems(active,horizon);
        const int page=5;
        if(offset>=rows.Count)offset=0;
        if(rows.Count==0){
            var later=TimelineItems(active,0).FirstOrDefault();
            var empty=new StackPanel();
            Add(empty,T(later==null?"没有已排期的资产":"这段时间没有到期项",15,ink,true));
            if(later!=null){
                Add(empty,Line("下一项   "+later.Due+"   "+later.Name,13,muted),7);
                Add(empty,B("查看全部日期",()=>{horizon=0;offset=0;rebuild();},"#DAF2EA",green),12);
            }else if(active.Any(e=>InSlice(e,Slice.Unknown))){
                Add(empty,T("补充到期日后，资产会按日期显示在这里。",13,muted),6);
                Add(empty,B("查看待补日期",()=>Navigate(0,null,null,Slice.Unknown)),12);
            }else Add(empty,T("设置今天或之后的到期日，即可在这里查看。",13,muted),6);
            Add(pane,Box(empty,"#F1F6F8",17),14);return;
        }
        var items=rows.Skip(offset).Take(page).ToList();
        var near=rows.Count(e=>e.Days<=7);
        var nextMonth=rows.Count(e=>e.Days>7&&e.Days<=30);
        var laterCount=rows.Count-near-nextMonth;
        var distribution=new Grid{Height=6};
        int index=0;
        foreach(var bucket in new[]{new{N=near,Color=coral,Label="今天至第 7 天"},new{N=nextMonth,Color="#ECA24F",Label="第 8 至 30 天"},new{N=laterCount,Color=green,Label="30 天以后"}}){
            if(bucket.N==0)continue;
            distribution.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(bucket.N,GridUnitType.Star)});
            var bar=new Border{Background=Paint(bucket.Color),CornerRadius=new CornerRadius(3),Margin=Space(index==0?0:3)};
            bar.ToolTip=bucket.Label+" · "+bucket.N+" 条";Grid.SetColumn(bar,index++);Add(distribution,bar);
        }
        Add(pane,Pair(T("7 天内到期 "+near+" 条",12,near>0?coral:muted,true),T("共 "+rows.Count+" 条",12,muted)),12);
        Add(pane,distribution,7);
        for(int i=0;i<items.Count;i++){
            var e=items[i];
            string tone=e.Days<=7?coral:e.Days<=30?amber:green;
            var line=new DockPanel();
            var date=new StackPanel{Width=54,VerticalAlignment=VerticalAlignment.Center};
            Add(date,T(e.Due.Substring(5).Replace("-","/"),15,ink,true));
            Add(date,T(e.Due.Substring(0,4),11,muted),1);
            Add(line,date);
            var rail=new Grid{Width=22,Height=56,Margin=Space(0,0,10)};
            var track=new Border{Background=Paint("#D8E6EB"),Width=2,Margin=Space(0,i==0?28:0,0,i==items.Count-1?28:0)};
            rail.Children.Add(track);
            rail.Children.Add(new System.Windows.Shapes.Ellipse{Height=11,Width=11,Fill=Paint(e.Days>7&&e.Days<=30?"#ECA24F":tone),Stroke=Paint("White"),StrokeThickness=1.5});
            Add(line,rail);
            var badge=Box(T(e.TimeLabel,12,tone,true),e.Days<=7?"#FDEDE9":e.Days<=30?"#FFF2E4":"#E5F4F0",7,7);
            badge.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(badge,Dock.Right);Add(line,badge);
            var desc=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=Space(0,0,8)};
            Add(desc,Line(e.Server?ServerLabel(e):e.Name,14,ink,true));
            Add(desc,Line(LabelFor(e)+"   ·   "+(e.Linked?"CertD":Show(e.Provider,"未填服务商")),12,muted),4);
            Add(line,desc);
            Add(pane,Tile(line,()=>OpenEntry(e)));
        }
        if(rows.Count>page){
            var buttons=Row();
            var prev=SummaryAction("上一页",()=>{offset-=page;rebuild();});prev.IsEnabled=offset>0;Add(buttons,prev);
            var next=SummaryAction("下一页",()=>{offset+=page;rebuild();});next.IsEnabled=offset+page<rows.Count;next.Margin=Space(7);Add(buttons,next);
            Add(pane,Pair(T((offset/page+1)+" / "+((rows.Count+page-1)/page),12,muted,true),buttons),5);
        }
    }
    void Costs(StackPanel pane,List<Entry> servers,Action rebuild){
        var controls=Row();
        Add(controls,Toggle("月均",!yearly,()=>{yearly=false;rebuild();}));
        Add(controls,Toggle("年化",yearly,()=>{yearly=true;rebuild();}));
        Add(pane,TitleRow("服务器费用","card",controls));
        if(servers.Count==0){Add(pane,T("添加服务器并填写费用及周期后，按币种汇总。",13,muted),12);return;}
        var entries=servers.Select(e=>new{Server=e,Fee=ServerFee.For(e)}).ToList();
        var included=entries.Where(x=>x.Fee.Reason==null).ToList();
        Add(pane,T("已计入 "+included.Count+" / "+servers.Count+" 台   ·   按币种估算",12,muted),10);
        foreach(var group in included.GroupBy(x=>x.Fee.Code).OrderBy(x=>x.Key)){
            decimal sum=group.Sum(x=>yearly?x.Fee.Annual:x.Fee.Monthly);
            var row=Pair(T(group.Key,14,green,true),T(ServerFee.Display(sum),20,ink,true));
            Add(pane,Box(row,"#F0F5FD",10,8),8);
        }
        if(included.Count==0)Add(pane,T("暂无可汇总的费用",15,ink,true),12);
        Add(pane,T("按每周期续费金额折算，不换汇。已过期、不续费或信息不全的记录不计入。",12,muted),9);
        Add(pane,B(showFees?"收起费用明细":"查看明细及未计入原因",()=>{showFees=!showFees;rebuild();},"#E6EFF3",ink),12);
        if(!showFees)return;
        foreach(var item in entries.OrderBy(x=>x.Fee.Reason==null?1:0)){
            var server=item.Server;
            var fee=item.Fee;
            var panel=new StackPanel();
            Add(panel,Line(ServerLabel(server),13,ink,true));
            Add(panel,T(fee.Reason??(fee.Code+" "+ServerFee.Display(fee.Amount)+" / "+fee.Months+" 个月"),12,fee.Reason==null?green:amber),4);
            var row=Tile(Pair(panel,T("→",16,green)),()=>OpenEntry(server),"#F4F7F9",10);
            row.ToolTip="查看服务器并编辑续费信息";Add(pane,row,7);
        }
    }
    void Welcome(){
        var header=new StackPanel();
        Add(header,T("在这台电脑上开始",23,ink,true));
        Add(header,T("添加资产后，在这里查看到期时间、待处理事项和服务器费用。",14,muted),8);
        var picture=new Grid{Width=162,Height=92,Margin=Space(16,0,4,0)};
        var paths=new[]{
            new[]{"M1,47 L79,11 L159,47 L80,88 Z","#B1E5D7"},
            new[]{"M1,36 L79,0 L159,36 L80,77 Z","#F8FFFD"},
            new[]{"M1,36 L80,77 L80,86 L1,45 Z","#39AC95"},
            new[]{"M80,77 L159,36 L159,45 L80,86 Z","#167666"},
            new[]{"M30,36 L77,14 L126,36 L78,59 Z","#BFEFE0"},
            new[]{"M46,31 L79,16 L111,31 L78,47 Z","#174460"},
            new[]{"M46,31 L78,47 L78,57 L46,41 Z","#098474"},
            new[]{"M78,47 L111,31 L111,41 L78,57 Z","#19B594"}
        };
        foreach(var p in paths)picture.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(p[0]),Fill=Paint(p[1])});
        header.VerticalAlignment=VerticalAlignment.Center;
        Add(view,Box(Pair(header,picture),"#E0F4EF",23),20);
        var create=new StackPanel();
        Add(create,T("第一次使用 PortBook",17,ink,true));
        Add(create,T("先登记服务器，也可以单独保存应用账号。SSH 密钥可稍后设置。",13,muted),9);
        Add(create,B("手动添加服务器",()=>Edit(null),green,"White"),16);
        Add(create,B("添加网站或应用账号",()=>EditAccount(null)),8);
        var connect=new StackPanel();
        Add(connect,T("另一台电脑已能连接服务器",17,ink,true));
        Add(connect,T("让本机终端和 AI 助手也能用 SSH 登录同一台服务器。",13,muted),9);
        Add(connect,B("为这台电脑申请 SSH 访问",()=>PairDevices(),"#DDF4EB",green),16);
        Add(connect,B("已收到授权文件，直接导入",()=>PairDevices(null,true)),8);
        Add(view,TwoColumns(Box(create,"White",21),Box(connect,"White",21)),14);
        var restore=new StackPanel();
        Add(restore,T("已有 PortBook 备份？",16,ink,true));
        Add(restore,T("用备份口令预览记录，核对后再恢复。SSH 登录需要单独配置。",13,muted),5);
        Add(view,Box(Pair(restore,B("从备份恢复",()=>OpenBackup(true),green,"White"))),14);
    }
}
