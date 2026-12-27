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
            case "grid":shape="M2,2 H9 V9 H2 Z M15,2 H22 V9 H15 Z M2,15 H9 V22 H2 Z M15,15 H22 V22 H15 Z";break;
            case "server":shape="M2,3 H22 V10 H2 Z M2,14 H22 V21 H2 Z M6,6.5 H7 M6,17.5 H7";break;
            case "clock":shape="M12,2 A10,10 0 1 1 11.99,2 M12,6 V12 L16,14";break;
            case "alert":shape="M12,2 L23,21 H1 Z M12,9 V13 M12,17 V17.3";break;
            case "key":shape="M10,13 A6,6 0 1 1 13,16 L7,22 H2 V17 L4,15 H7 V13 Z M17,7 L17.5,7.5";break;
            case "search":shape="M18,10 A8,8 0 1 1 2,10 A8,8 0 0 1 18,10 M16,16 L22,22";break;
            case "calendar":shape="M3,5 H21 V21 H3 Z M7,2 V7 M17,2 V7 M3,10 H21 M8,15 H10 M14,15 H16";break;
            default:shape="M2,5 H22 V20 H2 Z M2,10 H22 M6,15 H10";break;
        }
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Stroke=Paint(color),StrokeThickness=1.7,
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
        var b=B(label,action,selected?green:"#EDF3F5",selected?"White":muted);
        b.Padding=Space(10,6,10,6);b.Margin=Space(4);
        return b;
    }
    static FrameworkElement Metric(string title,int n,string note,string icon,string color,string tint,Action open){
        var stack=new StackPanel();
        Add(stack,Pair(T(title,13,muted,true),Box(OverviewIcon(icon,color,17),tint,7,9)));
        Add(stack,Pair(T(n.ToString(),29,n==0?ink:color,true),T("→",18,muted)),2);
        Add(stack,Line(note,12,muted),4);
        var tile=Tile(stack,open,"White",15);tile.ToolTip="查看"+title;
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
        var head=new StackPanel();
        Add(head,T("资产概览",26,ink,true));
        Add(head,T(overviewDay.ToString("yyyy 年 M 月 d 日  dddd",CultureInfo.GetCultureInfo("zh-CN"))+"    ·    本机账簿",12,muted),4);
        var actions=Row();actions.VerticalAlignment=VerticalAlignment.Center;
        var searchBox=Row();Add(searchBox,OverviewIcon("search",muted,14));
        var text=T("搜索资产   Ctrl + F",13,muted);text.Margin=Space(9);Add(searchBox,text);
        var find=Tile(searchBox,FindRecords,"White",10);find.Margin=Space(0,0,10);Add(actions,find);
        Add(actions,B("＋ 新增资产",()=>Edit(null),green,"White"));
        Add(view,Pair(head,actions),3);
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
            Metric("全部资产",active.Count,"不含已归档记录","grid",green,"#DDF4EB",()=>Navigate(0)),
            Metric("服务器",servers.Count,"查看连接与续费","server",blue,"#E6EFFF",()=>Navigate(1)),
            Metric("账号密码",accounts,"待补密码 "+active.Count(e=>InSlice(e,Slice.Missing))+" 条","key",purple,"#EFE9FC",()=>Navigate(Accounts)),
            Metric("30 天内到期",soon,"今天到期 "+active.Count(e=>!e.Account&&e.Days==0)+" 条","clock",amber,"#FFF0DC",()=>Navigate(0,null,null,Slice.Soon))
        };
        for(int i=0;i<tiles.Length;i++){tiles[i].Margin=Space(i==0?0:6,0,i==3?0:6);Add(metrics,tiles[i]);}
        Add(view,metrics,19);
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
            var badge=Box(T(count+"  →",13,urgent?coral:green,true),urgent?"#FCEAE5":"#E2F5F0",6,6);
            var item=Tile(Pair(T(Caption(condition),13,ink,true),badge),()=>Navigate(4,null,null,condition));
            Add(queue,item,6);
        }
        if(queue.Children.Count==0)Add(queue,T("目前没有到期提醒或异常记录。",13,green,true),10);
        if(active.Any(e=>e.Attention&&reasons.Count(part=>InSlice(e,part))>1))
            Add(queue,T("同一资产可能有多项提醒，查看全部时按资产去重。",12,muted),8);
        Add(tasks,queue,5);
        Add(right,Box(tasks));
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
                Add(links,Tile(summaryLine,()=>Navigate(1,entry.Id),"#F3F7F9",10),9);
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
        Add(pane,T("共 "+rows.Count+" 条   ·   按本机日期排序",12,muted),8);
        for(int i=0;i<items.Count;i++){
            var e=items[i];
            string tone=e.Days<=7?coral:e.Days<=30?amber:green;
            var line=new DockPanel();
            var date=new StackPanel{Width=54,VerticalAlignment=VerticalAlignment.Center};
            Add(date,T(e.Due.Substring(5).Replace("-","/"),15,ink,true));
            Add(date,T(e.Due.Substring(0,4),11,muted),1);
            Add(line,date);
            var rail=new Grid{Width=22,Height=60,Margin=Space(0,0,10)};
            var track=new Border{Background=Paint("#D8E6EB"),Width=2,Margin=Space(0,i==0?30:0,0,i==items.Count-1?30:0)};
            rail.Children.Add(track);
            rail.Children.Add(new System.Windows.Shapes.Ellipse{Height=11,Width=11,Fill=Paint(tone),Stroke=Paint("White"),StrokeThickness=1.5});
            Add(line,rail);
            var badge=Box(T(e.TimeLabel,12,tone,true),e.Days<=7?"#FDEDE9":e.Days<=30?"#FFF2E4":"#E5F4F0",7,7);
            badge.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(badge,Dock.Right);Add(line,badge);
            var desc=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=Space(0,0,8)};
            Add(desc,Line(e.Server?ServerLabel(e):e.Name,14,ink,true));
            Add(desc,Line(LabelFor(e)+"   ·   "+(e.Linked?"CertD":Show(e.Provider,"未填服务商")),12,muted),4);
            Add(line,desc);
            int category=e.Server?1:e.Api?3:2;
            Add(pane,Tile(line,()=>Navigate(category,e.Id)));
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
            Add(pane,Box(row,"#ECF7F3",10,8),8);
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
            var row=Tile(Pair(panel,T("→",16,green)),()=>Navigate(1,server.Id),"#F4F7F9",10);
            row.ToolTip="查看服务器并编辑续费信息";Add(pane,row,7);
        }
    }
    void Welcome(){
        var header=new StackPanel();
        Add(header,T("在这台电脑上开始",23,ink,true));
        Add(header,T("添加资产后，在这里查看到期时间、待处理事项和服务器费用。",14,muted),8);
        Add(view,Box(header,"#E0F4EF",23),20);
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
    }
}
