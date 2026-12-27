using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Input;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public partial class PortBook : Window {
    const string ink="#163248",muted="#587083",green="#007965",navy="#102738",accent="#80E3C2",amber="#A84619",pale="#F1F5F7";
    const int Accounts=6,Home=7;
    readonly string[] filters={"全部资产","服务器","证书","API","待处理","已归档","账号密码"};
    int filter=Home;
    Border left;
    DockPanel detail;
    string chosen;
    Book book;
    bool syncing;
    CheckBox certSwitch;
    StackPanel nav=new StackPanel(), list=new StackPanel(),view=new StackPanel();
    ScrollViewer scroll;
    TextBox search=new TextBox();
    TextBlock status;
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static Thickness Space(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    static TextBlock T(string text,double size=14,string color=ink,bool bold=false){
        return new TextBlock{Text=text,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    static Border Box(UIElement body,string color="White",double pad=18,double radius=12){
        return new Border{Child=body,Padding=new Thickness(pad),Background=Paint(color),CornerRadius=new CornerRadius(radius)};
    }
    static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
    static Button B(object title,Action action,string bg="#E7EEF2",string fg=ink){
        var b=new Button{Content=title,Background=Paint(bg),Foreground=Paint(fg),Margin=Space(0,0,7,0)};
        b.Click+=(s,a)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"PortBook",MessageBoxButton.OK,MessageBoxImage.Warning);}};
        return b;
    }
    static DockPanel Pair(UIElement a,UIElement b){
        var d=new DockPanel();DockPanel.SetDock(b,Dock.Right);d.Children.Add(b);d.Children.Add(a);return d;
    }
    static ScrollViewer Scroll(UIElement body){return new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
    static void Add(Panel p,FrameworkElement e,double gap=0){if(gap!=0)e.Margin=Space(0,gap);p.Children.Add(e);}
    static string Show(string val,string empty="待补充"){return String.IsNullOrWhiteSpace(val)?empty:val;}
    static string Mark(Entry e){return e.Account?"ID":e.Api?"API":e.Server?"SSH":"TLS";}
    static string LabelFor(Entry e){return e.Kind=="API"?"AI 与应用接口":e.Kind;}
    static string Color(Entry e){return e.Hold||e.Days<=30?amber:e.Days==int.MaxValue?muted:green;}
    public PortBook(Book data){
        book=data;

        this.Title="PortBook v0.6.0    /    通用版";
        revealTimer.Tick+=(s,a)=>HidePassword();
        PreviewKeyDown+=(s,a)=>{
            if(a.Key==Key.Escape){
                if(exposed!=null)HidePassword();
                else if(search.IsKeyboardFocused)search.Clear();
            }
            if(a.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){
                FindRecords();a.Handled=true;
            }
        };
        Deactivated+=(s,a)=>HidePassword();
        Closed+=(s,a)=>HidePassword();
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1210,SystemParameters.WorkArea.Width);Height=Math.Min(814,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(940,Width);MinHeight=Math.Min(575,Height);
        Background=Paint(pale);FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;
        var layout=new Grid();Content=layout;
        foreach(double width in new[]{176.0,287.0,0.0})layout.ColumnDefinitions.Add(new ColumnDefinition{Width=width>0?new GridLength(width):new GridLength(1,GridUnitType.Star)});
        var side=new DockPanel();
        var foot=new StackPanel();
        var showCerts=new CheckBox{Content="显示网站证书",IsChecked=book.CertificatesEnabled,Foreground=Paint("#DBEBEF"),FontSize=13,Margin=Space(2,0,0,15)};
        showCerts.Click+=(s,a)=>{
            try{
                book.ShowCertificates(showCerts.IsChecked==true);
                if(!book.CertificatesEnabled&&filter==2)Navigate(0);
                else Refresh();
                status.Text=book.CertificatesEnabled?"已显示网站证书 · 可手动检查站点 HTTPS，有效期以站点返回为准":"证书已隐藏 · 保留记录，不计入提醒和日历";
            }catch(Exception ex){showCerts.IsChecked=book.CertificatesEnabled;status.Text="无法保存显示设置 · "+ex.Message;}
        };
        certSwitch=showCerts;
        var access=B("让新电脑连服务器",()=>PairDevices(),accent,navy);
        access.Padding=Space(8,10,8,10);
        access.ToolTip="让你在另一台电脑上也能用 SSH 或 AI 助手连接服务器";
        Add(foot,access);
        Add(foot,showCerts,10);
        Add(foot,B("导出到期日历",Export,"#244457","White"));
        Add(foot,B("锁定并退出",Close,"#244457","White"),8);
        DockPanel.SetDock(foot,Dock.Bottom);side.Children.Add(foot);
        var head=new StackPanel();
        Add(head,T("◈  PortBook",21,accent,true),6);
        Add(head,T("v0.6.0 · 通用版",13,"#C6DFEB"),6);
        Add(head,nav,21);
        side.Children.Add(Scroll(head));
        layout.Children.Add(Box(side,navy,16,0));
        var middle=new DockPanel();
        var top=new StackPanel();
        Add(top,Pair(T("资产目录",18,ink,true),B("＋ 新增",()=>{if(filter==Accounts)EditAccount(null);else Edit(null);},green,"White")),4);
        Add(top,Pair(T("搜索当前目录",12,muted),T("Ctrl + F",12,muted,true)),17);
        search.ToolTip="名称、账号、地址、服务商或所属服务器。多个关键词用空格分隔，按 Esc 清空搜索。";
        search.TextChanged+=(s,a)=>{if(!navigating){cards.ScrollToTop();Refresh();}};Add(top,search,7);
        Add(top,summary,8);
        DockPanel.SetDock(top,Dock.Top);middle.Children.Add(top);
        cards=Scroll(list);cards.Margin=Space(0,6,0,14);middle.Children.Add(cards);
        left=Box(middle,"White",16,0);Grid.SetColumn(left,1);layout.Children.Add(left);
        detail=new DockPanel{Margin=Space(23,18,20,10)};
        status=T("本地记录  ·  服务状态以最近一次核验为准",12,muted);
        status.Margin=Space(0,9,0,6);DockPanel.SetDock(status,Dock.Bottom);detail.Children.Add(status);
        scroll=Scroll(view);detail.Children.Add(scroll);
        view.Margin=Space(0,0,8,0);Grid.SetColumn(detail,2);layout.Children.Add(detail);
        var dateTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        Action checkDate=()=>{if(filter==Home&&overviewDay!=DateTime.Today)Refresh();};
        dateTimer.Tick+=(s,a)=>checkDate();
        Loaded+=(s,a)=>dateTimer.Start();
        Closed+=(s,a)=>dateTimer.Stop();
        Activated+=(s,a)=>checkDate();
        Refresh();
    }
    void Refresh(){
        HidePassword();
        nav.Children.Clear();list.Children.Clear();view.Children.Clear();scroll.ScrollToTop();
        bool home=filter==Home;
        left.Visibility=home?Visibility.Collapsed:Visibility.Visible;
        Grid.SetColumn(detail,home?1:2);Grid.SetColumnSpan(detail,home?2:1);
        var start=B(Pair(T("资产概览",14,home?navy:"#DBEBEF",true),OverviewIcon("grid",home?navy:accent,16)),()=>Navigate(Home),home?accent:navy);
        start.HorizontalContentAlignment=HorizontalAlignment.Stretch;start.Padding=Space(12,11,12,11);
        Add(nav,start);
        foreach(int i in new[]{0,1,Accounts,2,3,4,5}){
            if(i==2&&!book.CertificatesEnabled)continue;
            int j=i;int count=book.VisibleItems.Count(e=>Matches(e,j));
            string label=filters[j]=="API"?"AI 与 API":filters[j];
            var btn=B(Pair(T(label,14,i==filter?navy:"#DBEBEF",true),T(count.ToString(),12,i==filter?navy:"#A2C2CA")),()=>Navigate(j),i==filter?accent:navy);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Padding=Space(12,11,12,11);Add(nav,btn,5);
        }
        if(home){chosen=null;Overview();return;}
        var shown=BuildCatalog();
        var current=shown.FirstOrDefault(e=>e.Id==chosen)??shown.FirstOrDefault();
        chosen=current==null?null:current.Id;
        foreach(var e in shown){
            var stack=new StackPanel();
            Add(stack,Pair(T(e.Name,15,ink,true),T(Mark(e),11,green,true)));
            var source=SourceOf(e);
            if(source!=null)Add(stack,T("来自 "+ServerLabel(source),12,green,true),5);
            Add(stack,T(e.Account?Show(e.User,Show(e.Host,Show(e.Container,"未录入账号"))):Show(e.ConnectionHost(),"未录入地址"),12,muted),6);
            bool issue=e.Linked&&e.Certd!=null&&e.Certd.Warning();
            if(e.Account&&!e.Archived)Add(stack,AccountTags(e),8);
            else Add(stack,T(e.Archived?"已归档":e.Hold?"主机待核验  ·  "+e.TimeLabel:issue?"CertD 异常  ·  "+e.TimeLabel:e.TimeLabel,12,issue?amber:Color(e),true),10);
            var item=B(stack,()=>{chosen=e.Id;Refresh();},chosen==e.Id?"#DDF4EB":"#F5F8FA");
            item.HorizontalContentAlignment=HorizontalAlignment.Stretch;item.Padding=Space(14,15,14,15);Add(list,item,7);
        }
        if(current==null&&HasCriteria){
            Add(view,T("没有符合条件的记录",19,ink,true),28);
            Add(view,T("可以换个关键词，或清除筛选查看当前目录的全部记录。",13,muted),8);
            Add(view,B("清除全部筛选",()=>Navigate(filter),green,"White"),15);
            return;
        }
        if(filter==Accounts){
            var origin=current==null?null:book.Items.FirstOrDefault(x=>x.Server&&x.Id==current.SourceId);
            if(origin!=null&&origin.DockerEnabled&&!origin.Archived)
                Add(view,Pair(T(origin.Name+" · "+origin.LastSync,12,muted),B("同步 Docker",()=>SyncDocker(origin),green,"White")),12);
            if(current==null)Add(view,T(search.Text.Length>0?"没有匹配的账号":"先选择应用，再填写账号",18,ink,true),24);
            if(current==null){AccountTemplates();return;}
        }else if(current==null){
            Add(view,T("这里还没有匹配的记录",18,ink,true),36);
            Add(view,T("切换目录、调整搜索词或新增一条记录。",13,muted),8);
            return;
        }
        Render(current);
    }
    bool Matches(Entry e,int i){return i!=Home&&(i==5?e.Archived:!e.Archived&&(i==0||i==4&&e.Attention||e.Kind==filters[i]));}
    Entry SourceOf(Entry e){
        return String.IsNullOrEmpty(e.SourceId)?null:book.Items.FirstOrDefault(x=>x.Server&&x.Id==e.SourceId);
    }
    bool MatchesSearch(Entry e,string term){
        if(e.Account){
            if(term=="需密码"||term=="无需密码"||term=="待确认")return e.Requirement()==term;
            if(term=="待补密码")return e.Requirement()=="需密码"&&String.IsNullOrEmpty(e.Secret);
            if(PasswordState(e)==term||e.ResultLabel()==term)return true;
        }
        var source=SourceOf(e);
        return String.Join(" ",e.Name,e.Host,e.ProviderLabel(),e.Role,e.User,e.Container,e.ImageName,e.CertDomain,source==null?"":source.Name+" "+source.Host).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
    }

    void Info(Panel p,string label,string val,bool copy=false){
        var l=T(label,12,muted);l.Width=99;
        var content=T(Show(val),13);
        var line=new DockPanel();line.Children.Add(l);
        if(copy&&!String.IsNullOrEmpty(val)){
            var btn=B("复制",()=>CopyValue(val));btn.Padding=Space(9,4,9,4);btn.Margin=Space(8);DockPanel.SetDock(btn,Dock.Right);line.Children.Add(btn);
        }
        line.Children.Add(content);Add(p,line,10);
    }
    void CopyValue(string value){Clipboard.SetText(value);status.Text="已复制到剪贴板";}
    void Render(Entry e){
        if(e.Account){RenderAccount(e);return;}
        Add(view,T(LabelFor(e)+"    /    "+Show(e.Role,"未分类"),12,muted),24);
        var buttons=Row();
        Add(buttons,B("编辑",()=>Edit(e)));
        if(e.Server&&!e.Archived){
            string site=e.OfficialSite();
            if(site!=null){
                var link=B("官网 ↗",()=>Process.Start(new ProcessStartInfo(site){UseShellExecute=true}),"#DDF4EB",green);
                link.ToolTip="在默认浏览器打开 "+site;
                link.Padding=Space(11,9,11,9);
                Add(buttons,link);
            }
            var login=B("打开 SSH",()=>{if(NasRoute.Automatic(e))NasAction(e,Login);else Login(e);},green,"White");login.IsEnabled=!e.Hold;Add(buttons,login);
        }
        if(!e.Server&&!e.Api&&!e.Archived)Add(buttons,B("检查网站 HTTPS",()=>Query(e),green,"White"));
        var title=T(e.Name,24,ink,true);
        if(e.OfficialSite()==null)Add(view,Pair(title,buttons),8);
        else{
            var heading=Pair(title,buttons);
            buttons.VerticalAlignment=VerticalAlignment.Center;
            heading.SizeChanged+=(s,a)=>{
                bool narrow=heading.ActualWidth<455;
                DockPanel.SetDock(buttons,narrow?Dock.Bottom:Dock.Right);
                buttons.Margin=Space(0,narrow?8:0);
            };
            Add(view,heading,8);
        }
        if(e.Server&&!e.Archived)RelatedRecords(e);
        if(e.Hold)Add(view,Box(T("主机身份待核验，已暂停连接。请通过服务商控制台核对原实例和主机指纹。",13,amber,true),"#FCE9D9",13),14);
        var info=new StackPanel();
        Add(info,Pair(T(e.Server?"SSH 连接":e.Api?"API 接口":"网站证书",16,ink,true),T(Mark(e),13,green,true)));
        Info(info,NasRoute.Automatic(e)?"主地址":e.Server?"登录目标":e.Api?"接口地址":"检查域名",e.Server?e.User+"@"+e.Host+":"+e.Port:e.Host,true);
        if(e.Server){
            if(NasRoute.Automatic(e)&&!e.Archived){
                Info(info,"Tailscale",Show(NasRoute.Tail(e),e.TailName),Book.TailIp(NasRoute.Tail(e)));
                Add(info,Pair(T("自动连接  ·  主地址优先",13,green,true),B("检测连接",()=>NasAction(e,null))),10);
                Add(info,Pair(T("通过主地址获取服务器授权页",12,muted),B("Tailscale 登录 ↗",()=>OpenNasLogin(e))),8);
            }
            if(!e.Archived){
                Add(info,B("配置服务与连接",()=>Settings(e)),10);
                if(e.DockerEnabled)Add(info,Pair(T(Show(e.LastSync,"尚未同步")+"  "+e.LastDockerRoute,12,muted),B("同步 Docker",()=>SyncDocker(e),green,"White")),10);
                if(!String.IsNullOrEmpty(e.CertDb))Add(info,B("关联 CertD 证书",()=>LinkCertificate(e)),10);
            }
            Info(info,"本机私钥",e.Key,true);
            Info(info,"登录公钥指纹",e.Fingerprint,true);
            Info(info,"主机信任文件",e.Hosts,true);
            Info(info,"主机指纹",e.HostPrint,true);
            try{
                string cmd="ssh.exe "+Book.Arguments(e);
                Add(info,Pair(T("密钥路径与公钥记录已核对",12,green),B("复制 SSH 命令",()=>{
                    if(NasRoute.Automatic(e))NasAction(e,r=>CopyValue("ssh.exe "+Book.Arguments(r)));else CopyValue(cmd);
                })),14);
                Add(info,B("允许新电脑连接此服务器",()=>PairDevices(e),"#DDF4EB",green),10);
            }catch(Exception ex){Add(info,T(ex.Message,12,amber),12);}
        }else if(e.Api){
            Info(info,"API Key",String.IsNullOrEmpty(e.Secret)?"未保存":"已加密保存");
            if(!String.IsNullOrEmpty(e.Secret))Add(info,B("复制 API Key",()=>{if(Confirm("将密钥复制到系统剪贴板？剪贴板历史和同步可能保留副本。"))CopyValue(e.Secret);}),10);
        }
        if(!String.IsNullOrEmpty(e.Checked))Info(info,"上次核对",e.Checked);
        Add(view,Box(info),15);
        if(e.Linked){
            var panel=new StackPanel();
            var report=e.Certd;
            Add(panel,Pair(T("CertD  /  "+e.CertDomain,16,ink,true),B("同步状态",()=>SyncCertd(e),green,"White")));
            if(report==null)Add(panel,T("点击同步，从关联服务器读取到期日和最近一次自动化任务结果。",13,muted),10);
            else {
                Info(panel,"仓库状态",CertdReport.Describe(report.state)+"    ·    "+report.expires+" 到期");
                Info(panel,"定时计划",report.Timer()+"    ·    按 CertD 时区");
                var result=CertdReport.Describe(report.task);
                Add(panel,T("最近任务    "+result+"     "+Show(report.started,"时间未知"),14,report.task=="error"?amber:ink,true),14);
                if(report.task!="skip")
                    Info(panel,"步骤结果","申请 "+CertdReport.Describe(report.apply)+"    /    1Panel 部署 "+CertdReport.Describe(report.deploy));
                Info(panel,"同步时间",report.fetched+"    ·    本机时间");

                if(report.WebsiteDue!=null)
                    Info(panel,"网站到期日",report.WebsiteDue+"    ·    "+report.WebsiteChecked+" 检查");
                if(report.WebsiteDue!=null&&report.WebsiteDue!=report.expires.Substring(0,10))
                    Add(panel,T("上次网站检查与仓库到期日不同，请重新检查网站 HTTPS。",13,amber),8);
            }
            Add(view,Box(panel),12);
        }
        var bill=new StackPanel();
        Add(bill,Pair(T("到期与续费",16,ink,true),T(e.TimeLabel,13,Color(e),true)));
        Info(bill,"服务商",e.ProviderLabel());
        Info(bill,"到期日",e.NoDue?"无固定期限":e.Due);
        if(!e.NoDue||!String.IsNullOrEmpty(e.Price))Info(bill,"费用与周期",Show(e.Price)+"    /    "+Show(e.Cycle)+"    ·    "+Show(e.Auto,"待确认"));
        if(!e.NoDue&&e.Certd==null)Add(bill,B("更新续费信息",()=>Edit(e,true)),13);
        Add(view,Box(bill),12);
        if(!String.IsNullOrEmpty(e.Notes)){Add(view,T("维护备注",13,ink,true),16);Add(view,T(e.Notes,13,muted),6);}
        RecordActions(e);
    }
    void RecordActions(Entry e){
        var bar=Row();
        Add(bar,B(e.Archived?"恢复记录":"归档",()=>{var next=e.Copy();next.Archived=!e.Archived;Save(next);}));
        Add(bar,B("打开数据目录",()=>{Directory.CreateDirectory(Book.Folder);Process.Start("explorer.exe","\""+Book.Folder+"\"");}));
        Add(view,bar,17);
    }
    void Save(Entry e){
        bool editing=book.Items.Any(x=>x.Id==e.Id);
        book.Put(e);
        if(editing){chosen=e.Id;Refresh();}
        else Navigate(e.Account?Accounts:Matches(e,filter)?filter:0,e.Id);
        status.Text="已保存「"+e.Name+"」"+(chosen==e.Id?" · "+DateTime.Now.ToString("HH:mm"):" · 已移出当前列表");
    }
    static bool Confirm(string message){return MessageBox.Show(message,"PortBook",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    void Login(Entry e){
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH","ssh.exe");
        var start=new ProcessStartInfo(path,Book.Arguments(e)){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal};
        Process.Start(start);
    }
    async void SyncCertd(Entry asset){
        if(syncing||connecting){status.Text="正在连接服务器，请稍后再试。";return;}
        var nas=book.Items.FirstOrDefault(x=>x.Server&&x.Id==asset.SourceId&&!x.Archived);
        if(asset.Archived||nas==null||String.IsNullOrEmpty(nas.CertDb)){status.Text="请先配置关联服务器的 CertD 路径。";return;}
        syncing=true;
        status.Text="正在读取 CertD 状态…";
        try{
            var route=await Task.Run(()=>NasRoute.Select(nas));
            var report=await Task.Run(()=>CertdReport.Fetch(route,asset.CertDomain));
            if(!book.Items.Contains(asset)||!book.Items.Contains(nas)||OwnedWindows.Count>0){
                status.Text="记录正在编辑或已更改，请稍后重新同步。";return;
            }
            var next=WithReport(asset,report);
            book.Put(next);
            if(!book.CertificatesEnabled){
                book.ShowCertificates(true);
                certSwitch.IsChecked=true;
            }
            Refresh();
            status.Text=NasRoute.Describe(route)+"  ·  CertD 同步完成  ·  最近任务"+CertdReport.Describe(report.task);
        }catch(Exception ex){status.Text="同步未完成，保留已保存的记录。"+ex.Message;}
        finally{syncing=false;}
    }
    static Entry WithReport(Entry asset,CertdReport report){
        if(asset.Certd!=null&&asset.Host==asset.Certd.WebsiteHost){
            report.WebsiteDue=asset.Certd.WebsiteDue;
            report.WebsiteChecked=asset.Certd.WebsiteChecked;
            report.WebsiteHost=asset.Host;
        }
        var next=asset.Copy();
        next.Certd=report;next.Due=report.expires.Substring(0,10);next.NoDue=false;
        return next;
    }
    async void Query(Entry e){
        status.Text="正在读取 "+e.Host+" 的 HTTPS 证书…";
        try{
            string due=await Task.Run(()=>Book.CheckCertificate(e.Host));
            if(!book.VisibleItems.Contains(e))return;
            status.Text=e.Host+" 证书到期日 "+due;
            if(e.Linked&&e.Certd!=null){
                var verified=e.Copy();
                verified.Certd=e.Certd.Copy();
                verified.Certd.WebsiteDue=due;
                verified.Certd.WebsiteHost=e.Host;
                verified.Certd.WebsiteChecked=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                verified.Checked=verified.Certd.WebsiteChecked+" · 已验证 "+e.Host;
                Save(verified);
                status.Text="网站到期日已单独保存，续费提醒仍按 CertD 仓库计算。";
                return;
            }
            if(Confirm("已验证 "+e.Host+" 的 HTTPS 证书，是否将到期日更新为 "+due+"？")){
                var next=e.Copy();next.Due=due;next.NoDue=false;next.Checked=DateTime.Now.ToString("yyyy-MM-dd HH:mm")+" · 已验证 "+e.Host;Save(next);
            }
        }catch(Exception ex){status.Text="未更新证书日期 · "+ex.Message;}
    }
    void Export(){
        if(!book.Upcoming.Any()){MessageBox.Show("请先填写至少一个今天或以后的到期日。");return;}
        var dialog=new SaveFileDialog{FileName="PortBook-到期提醒.ics",Filter="日历文件|*.ics"};
        if(dialog.ShowDialog(this)==true){File.WriteAllText(dialog.FileName,book.Calendar(),new System.Text.UTF8Encoding(false));status.Text="已导出名称与日期。请导入日历，并核对 30、7、1 天提醒。";}
    }

    void Edit(Entry original,bool renewal=false){
        var e=original==null?new Entry{Id=Guid.NewGuid().ToString("N"),Kind=filter==3?"API":filter==2?"证书":"服务器",Port="22",Hosts=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","known_hosts")}:original.Copy();
        var dialog=new Window{Owner=this,Title=renewal?"更新续费信息":original==null?"新增资产":"编辑记录",Width=Math.Min(608,Width),Height=Math.Min(736,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint(pale),FontFamily=FontFamily};
        var area=new DockPanel{Margin=new Thickness(21)};
        var form=new StackPanel{Margin=Space(0,0,13,9)};
        var bottom=Row();bottom.Margin=Space(0,12);DockPanel.SetDock(bottom,Dock.Bottom);
        area.Children.Add(bottom);area.Children.Add(Scroll(form));dialog.Content=area;
        var fields=new Dictionary<string,TextBox>();
        Action<Panel,string,string,string> field=(container,id,title,value)=>{
            Add(container,T(title,13,muted),12);
            var input=new TextBox{Text=value??""};fields[id]=input;
            if(id=="notes"){input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.MinHeight=66;}
            if(id=="key"||id=="hosts"){
                var choose=B("选择文件",()=>{var pick=new OpenFileDialog{InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh")};if(pick.ShowDialog(dialog)==true)input.Text=pick.FileName;});
                Add(container,Pair(input,choose),4);
            }else Add(container,input,4);
        };
        var type=new ComboBox{ItemsSource=book.CertificatesEnabled?new[]{"服务器","API","证书","账号密码"}:new[]{"服务器","API","账号密码"},SelectedValue=e.Kind,IsEnabled=original==null,Padding=new Thickness(8)};
        var server=new StackPanel();var password=new PasswordBox{Padding=new Thickness(9),MaxLength=8192};
        var api=new StackPanel();var unlock=new CheckBox{Content="已在服务商控制台核验身份，并更新了可信主机记录",Margin=Space(0,12)};
        if(!renewal){
            Add(form,T("资产类型",13,muted));Add(form,type,5);
            field(form,"name","名称",e.Name);field(form,"role","用途或项目",e.Role);
            field(form,"host",book.CertificatesEnabled?"服务器地址 / 证书检查域名 / API 基础网址":"服务器地址 / API 基础网址",e.Host);
            field(server,"user","SSH 用户名",e.User);field(server,"port","SSH 端口",e.Port);
            field(server,"key","私钥路径（旁边应有同名 .pub 文件）",e.Key);
            field(server,"hosts","主机信任文件（已核验的 ED25519 记录）",e.Hosts);
            if(e.Hold)server.Children.Add(unlock);
            Add(form,server);
            Add(api,T("API Key · 留空保留原值",13,muted),12);Add(api,password,5);
            Add(api,T("密钥仅填在此处。接口网址不要附带查询参数或密钥。",12,muted),6);
            Add(form,api);
            Action vis=()=>{server.Visibility=(string)type.SelectedItem=="服务器"?Visibility.Visible:Visibility.Collapsed;api.Visibility=(string)type.SelectedItem=="API"?Visibility.Visible:Visibility.Collapsed;};
            type.SelectionChanged+=(s,a)=>{
                if((string)type.SelectedItem=="账号密码"){
                    if((fields.Values.Any(f=>f.CanUndo)||password.SecurePassword.Length>0)&&
                        !Confirm("切换到账号表单会放弃本次未保存的输入。继续吗？")){
                        type.SelectedItem=a.RemovedItems.Count>0?a.RemovedItems[0]:e.Kind;return;
                    }
                    dialog.DialogResult=true;return;
                }
                vis();
            };vis();
        }
        field(form,"provider","服务商或签发管理方",e.ProviderLabel());
        field(form,"due","到期日 · yyyy-MM-dd（未知留空）",e.Due);
        var never=new CheckBox{Content="无固定到期日",IsChecked=e.NoDue};
        never.Checked+=(s,a)=>fields["due"].IsEnabled=false;never.Unchecked+=(s,a)=>fields["due"].IsEnabled=true;
        fields["due"].IsEnabled=!e.NoDue;Add(form,never,9);
        if(e.Linked&&e.Certd!=null){
            fields["due"].IsEnabled=never.IsEnabled=fields["name"].IsEnabled=false;
            Add(form,T("此记录的名称和到期日由 CertD 同步。",12,muted),7);
        }
        field(form,"price","每个周期的续费金额和币种 · 如 120 元、USD 15 或 HKD 80",e.Price);
        field(form,"cycle","计费周期 · 如 月付、季付、半年付、年付 或 2 年",e.Cycle);
        var estimate=T("",12,muted);Add(form,estimate,6);
        Action preview=()=>{
            estimate.Visibility=(string)type.SelectedItem=="服务器"?Visibility.Visible:Visibility.Collapsed;
            var fee=ServerFee.Parse(fields["price"].Text,fields["cycle"].Text);
            estimate.Text=fee.Reason??("按此单价折算每月 "+fee.Code+" "+ServerFee.Display(fee.Monthly));
        };
        fields["price"].TextChanged+=(s,a)=>preview();fields["cycle"].TextChanged+=(s,a)=>preview();
        type.SelectionChanged+=(s,a)=>preview();preview();
        var auto=new ComboBox{ItemsSource=new[]{"待确认","自动","手动","不续费"},SelectedValue=e.Auto,Padding=new Thickness(8)};
        Add(form,T("续费方式（仅记录）",13,muted),12);Add(form,auto,5);
        if(!renewal)field(form,"notes","备注 · 请勿填写密码或密钥",e.Notes);
        Func<string,string> get=id=>fields[id].Text.Trim();
        var save=B("保存记录",()=>{
            var n=e.Copy();
            n.Provider=get("provider");n.Auto=(string)auto.SelectedItem;n.Price=get("price");n.Cycle=get("cycle");
            n.NoDue=never.IsChecked==true;n.Due=n.NoDue?"":get("due");
            if(n.Due!=""&&n.Days==int.MaxValue)throw new Exception("日期请按 yyyy-MM-dd 填写，例如 2027-12-26。");
            if(!renewal){
                n.Name=get("name");n.Kind=(string)type.SelectedItem;n.Role=get("role");n.Host=get("host");n.Notes=get("notes");
                if(n.Name=="")throw new Exception("请填写资产名称。");
                if(n.Server){
                    n.User=get("user");n.Port=get("port");n.Key=get("key");n.Hosts=get("hosts");Book.Endpoint(n);
                    bool changed=n.Host!=e.Host||n.Port!=e.Port||n.User!=e.User||n.Key!=e.Key||n.Hosts!=e.Hosts;
                    if(changed||unlock.IsChecked==true||original==null){
                        if(n.Key!="")Book.PathOk(n.Key);
                        if(n.Hosts!="")Book.PathOk(n.Hosts);
                        n.Fingerprint=n.Key==""?null:Book.ReadPrint(n.Key+".pub",false,null);
                        n.HostPrint=n.Hosts==""?null:Book.ReadPrint(n.Hosts,true,Book.Address(n));n.Checked="已更新连接资料，尚未测试登录";
                        if(unlock.IsChecked==true&&n.HostPrint==null)throw new Exception("信任文件中还没有此地址的 ED25519 记录。");
                        if(unlock.IsChecked==true)n.Hold=false;
                        if((n.Fingerprint!=null||n.HostPrint!=null)&&!Confirm("保存下列本机指纹？请确认已核对服务器身份。\n登录公钥  "+Show(n.Fingerprint,"未找到，连接不可用")+"\n服务器  "+Show(n.HostPrint,"未找到，连接不可用")))return;
                    }
                }else if(n.Api){
                    Uri url;
                    if(n.Host!=""&&(!Uri.TryCreate(n.Host,UriKind.Absolute,out url)||url.Scheme!="https"||url.Query!=""||url.Fragment!=""||url.UserInfo!=""))throw new Exception("API 地址请填不含凭据、参数和片段的 HTTPS 基础网址，或留空。");
                    if(password.SecurePassword.Length>0)n.Secret=password.Password;
                }else{
                    if(!Book.ValidHost(n.Host))throw new Exception("证书检查请填写实际域名，例如 www.example.com。");
                    if(n.Host!=e.Host){
                        n.Checked="";
                        if(n.Certd!=null){
                            n.Certd=n.Certd.Copy();n.Certd.WebsiteDue=n.Certd.WebsiteChecked=n.Certd.WebsiteHost=null;
                        }
                    }
                }
            }
            Save(n);dialog.Close();
        },green,"White");
        Add(bottom,save);Add(bottom,B("取消",dialog.Close));
        bool openAccount=dialog.ShowDialog()==true;password.Clear();
        if(openAccount)EditAccount(null);
    }

    [STAThread]
    static int Main(string[] args){
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                app.Resources=(ResourceDictionary)XamlReader.Load(stream);
            using(var once=new System.Threading.Mutex(false,@"Local\PortBookCommunity")){
                bool locked;
                try{locked=once.WaitOne(0);}catch(System.Threading.AbandonedMutexException){locked=true;}
                if(!locked){MessageBox.Show("PortBook 已打开，请从任务栏切换。");return 0;}
                if(!Unlock())return 2;
                var data=new Book(Path.Combine(Book.Folder,"assets.dat"));
                data.Load();
                var window=new PortBook(data);
                app.MainWindow=window;app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                app.Run(window);
            }
            return 0;
        }catch(Exception ex){
            MessageBox.Show("无法打开本机记录，未覆盖数据。错误码 "+ex.HResult.ToString("X8"),"PortBook");
            return 1;
        }
    }
}
