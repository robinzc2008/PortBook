using System;
using System.Linq;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

public partial class PortBook {
    static readonly string[] Templates={"1Panel","CertD","Halo","Lsky Pro","MaxKB","思源笔记","Sun-Panel","Alist"};
    readonly DispatcherTimer revealTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
    TextBlock exposed;
    Button conceal;
    static string PasswordState(Entry e){return String.IsNullOrEmpty(e.Secret)?"未录入":"已录入";}
    void HidePassword(){
        revealTimer.Stop();
        if(exposed!=null)exposed.Text="••••••••••••";
        if(conceal!=null)conceal.Content="查看密码";
        exposed=null;conceal=null;
    }
    void Reveal(Entry e,TextBlock label,Button button){
        if(exposed!=null){HidePassword();return;}
        if(MessageBox.Show(this,"显示 "+e.Name+" 的密码 15 秒？请确认周围无人旁观，且未共享屏幕。",
           "PortBook",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(!IsActive || !button.IsVisible)return;
        label.Text=e.RevealPassword();
        exposed=label;conceal=button;button.Content="立即隐藏";
        revealTimer.Start();
    }
    void AccountTemplates(){
        var panel=new StackPanel();
        Add(panel,Pair(T("常用应用",16,ink,true),B("自定义账号",()=>EditAccount(null),green,"White")));
        Add(panel,T("点名称新建一条记录。同一应用可以保存多个账号。",13,muted),8);
        var wrap=new WrapPanel();
        foreach(string name in Templates){
            string template=name;
            var b=B(template,()=>EditAccount(null,template),"#E3F4EF",green);
            b.Margin=Space(0,0,8,8);Add(wrap,b);
        }
        Add(panel,wrap,16);
        Add(panel,T("仅保存你录入的内容。忘记密码可以先留空，重置后再补。",12,muted),5);
        Add(view,Box(panel),15);
    }
    void RenderAccount(Entry e){
        Add(view,T("账号密码    /    "+Show(e.Role,"其他"),12,muted),22);
        DetailTitle(view,e,B("编辑账号",()=>EditAccount(e),green,"White"));
        Add(view,AccountTags(e),10);
        var panel=new StackPanel();
        if(e.Container!=null){
            var owner=book.Items.FirstOrDefault(x=>x.Server&&x.Id==e.SourceId);
            Info(panel,"所属服务器",owner==null?"未关联":owner.Name+" · "+owner.Host);
            Info(panel,"Docker 容器",e.Container+"  ·  "+(e.ContainerState=="running"?"运行中":e.ContainerState=="missing"?"已找不到，保留记录":Show(e.ContainerState,"状态未知")));
            if(e.OverrideNeed!=null)Info(panel,"登录需求",e.Requirement()+"  ·  手动设置");
        }
        if(e.Requirement()!="无需密码"||!String.IsNullOrEmpty(e.User))Info(panel,"登录账号",e.User,true);
        if(!String.IsNullOrEmpty(e.Host)){
            Info(panel,e.AutoSite()?"1Panel 反代":"登录地址",e.Host,true);
            Uri addr;
            if(!e.Archived&&LoginAddress(e.Host,out addr)){
                var tools=new WrapPanel();
                var open=B("打开网站 ↗",()=>{HidePassword();Process.Start(new ProcessStartInfo(addr.AbsoluteUri){UseShellExecute=true});},green,"White");
                open.ToolTip=addr.AbsoluteUri;Add(tools,open);
                var report=T("",12,muted);report.Visibility=Visibility.Collapsed;
                Button check=null;
                check=B("检查站点",()=>{report.Visibility=Visibility.Visible;RunSiteCheck(addr,report,check);});
                Add(tools,check);Add(panel,tools,8);Add(panel,report,5);
            }
        }else if(e.Container!=null)Info(panel,"外网地址",e.ManualUrl?"已关闭自动填写":"未匹配到反代");
        if(!e.Archived&&!String.IsNullOrEmpty(e.Secret)){
            var mask=T("••••••••••••",15,ink,true);
            mask.FontFamily=new System.Windows.Media.FontFamily("Consolas,Microsoft YaHei UI");
            Button toggle=null;
            toggle=B("查看密码",()=>Reveal(e,mask,toggle),green,"White");
            var title=T("密码",12,muted);title.Width=99;
            var line=new DockPanel();line.Children.Add(title);line.Children.Add(Pair(mask,toggle));
            Add(panel,line,12);
            Add(panel,T("15 秒后自动隐藏。按 Esc 或切换窗口也会隐藏。",12,muted),10);
        }else if(e.Requirement()!="无需密码")Info(panel,"密码",e.Archived?"已归档，恢复后可查看":PasswordState(e));
        if(!String.IsNullOrWhiteSpace(e.Notes))Info(panel,"备注",e.Notes);
        Add(view,Box(panel),16);
        if(!e.Archived&&e.Requirement()!="无需密码"&&!String.IsNullOrEmpty(e.Secret)){
            var verify=new StackPanel();
            Add(verify,Pair(T("手动验证登录",15,ink,true),T(Show(e.ResultTime,"未记录"),12,muted)));
            Add(verify,T("请使用保存的密码在应用中登录，再记录结果。已登录的页面不能证明密码有效。",12,muted),7);
            var actions=new WrapPanel();
            Add(actions,B("登录成功",()=>RecordLogin(e,"登录成功"),green,"White"));
            Add(actions,B("登录失败",()=>RecordLogin(e,"登录失败"),"#FCE8D8",amber));
            if(e.LoginResult!=null)Add(actions,B("重置状态",()=>RecordLogin(e,null)));
            Add(verify,actions,12);Add(view,Box(verify),12);
        }
        RecordActions(e);
        if(filter==Accounts)AccountTemplates();
    }
    static string SiteCheck(Uri address){
        var req=(HttpWebRequest)WebRequest.Create(address);
        req.Method="GET";req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
        req.Timeout=req.ReadWriteTimeout=8000;req.KeepAlive=false;
        HttpWebResponse response;
        try{response=(HttpWebResponse)req.GetResponse();}
        catch(WebException ex){
            response=ex.Response as HttpWebResponse;
            if(response==null)return "连接失败  ·  "+ex.Status;
        }
        using(response){
            int code=(int)response.StatusCode;
            string message=code<300?"站点可达":code<400?"返回跳转":code==401?"需要登录":code==403?"禁止访问":code>=500?"服务异常":"请核对地址";
            return "HTTPS  "+code+"  ·  "+message+"  ·  未验证密码";
        }
    }
    async void RunSiteCheck(Uri address,TextBlock report,Button check){
        HidePassword();check.IsEnabled=false;report.Text="正在检查 HTTPS…";
        try{report.Text=await Task.Run(()=>SiteCheck(address));}
        catch(Exception){report.Text="检查失败，请核对网址和网络。";}
        finally{check.IsEnabled=true;}
    }
    static bool LoginAddress(string input,out Uri url){
        return Uri.TryCreate(input,UriKind.Absolute,out url)&&url.Scheme=="https"&&url.UserInfo==""&&
            url.Query==""&&url.Fragment==""&&!url.IsUnc&&url.Host.Length>0;
    }
    void RecordLogin(Entry e,string value){
        HidePassword();
        if(value!=null&&!Confirm("确认你已用这条记录的密码登录 "+e.Name+"，结果为「"+value+"」？"))return;
        var n=e.Copy();n.LoginResult=value;n.ResultTime=value==null?null:DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Save(n);
    }
    void EditAccount(Entry original,string template=null){
        HidePassword();
        AccountEditor(original,template).ShowDialog();
    }
    Window AccountEditor(Entry original,string template){
        var e=original==null?new Entry{Id=Guid.NewGuid().ToString("N"),Kind="账号密码",Name=template,
            NoDue=true,Role=template==null?"网站 / 应用":"自托管应用"}:original.Copy();
        var dialog=new Window{Title=original==null?"新增账号":"编辑账号",Width=Math.Min(540,Width),
            Height=Math.Min(760,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Paint(pale),FontFamily=FontFamily,ShowInTaskbar=false};
        if(IsVisible)dialog.Owner=this;
        var root=new DockPanel{Margin=new Thickness(22)};
        var bottom=Row();bottom.Margin=Space(0,14);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var form=new StackPanel{Margin=Space(0,0,12,4)};root.Children.Add(Scroll(form));dialog.Content=root;
        Add(form,FormSection("应用与网站","layers"));
        Func<string,string,TextBox> field=(caption,value)=>{
            Add(form,T(caption,13,muted),12);
            var input=new TextBox{Text=value??""};Add(form,input,4);return input;
        };
        var name=field("应用或网站名称",e.Name);
        var role=field("用途或项目",e.Role);
        Add(form,T("登录需求 · 手动选择后，同步时保留",13,muted),12);
        var need=new ComboBox{ItemsSource=new[]{"默认 · "+(e.Detected=="无需密码"?"无需密码":"需密码"),"需密码","无需密码","待确认"},Padding=new Thickness(7)};
        need.SelectedIndex=0;if(e.OverrideNeed!=null)need.SelectedItem=e.OverrideNeed;Add(form,need,4);
        Add(form,FormSection("登录信息","key"),17);
        var user=field("登录账号或邮箱 · 可稍后补充",e.User);
        Add(form,T(String.IsNullOrEmpty(e.Secret)?"密码 · 可稍后补充":"新密码 · 留空保留当前密码",13,muted),12);
        var pass=new PasswordBox{Padding=new Thickness(10,8,10,8),FontSize=14};
        Add(form,pass,4);
        Add(form,T("仅用当前 Windows 账户加密。此处保存不会更改应用密码。",12,green),5);
        var host=field("登录地址 · 可选，请勿包含密码、令牌或参数",e.Host);
        var follow=new CheckBox{Content="跟随 1Panel 反代地址",IsChecked=!e.ManualUrl&&(e.AutoSite()||String.IsNullOrEmpty(e.Host))};
        if(e.Container!=null){
            Add(form,follow,8);
            follow.Checked+=(s,a)=>host.Text=e.ProxyUrl??"";
            host.TextChanged+=(s,a)=>{if(host.Text!=(e.ProxyUrl??""))follow.IsChecked=false;};
        }
        var notes=field("备注 · 请勿填写密码、密钥或恢复码",e.Notes);
        notes.AcceptsReturn=true;notes.TextWrapping=TextWrapping.Wrap;notes.MinHeight=54;
        var edits=new PendingEdits(dialog,name,role,need,user,pass,host,follow,notes);
        var save=B("保存账号",()=>{
            var n=e.Copy();n.Name=name.Text.Trim();n.User=user.Text.Trim();n.Role=role.Text.Trim();
            n.Host=host.Text.Trim();n.Notes=notes.Text.Trim();
            if(e.Container!=null)n.ManualUrl=follow.IsChecked!=true;
            if(n.Name=="")throw new Exception("请填写应用或网站名称。");
            if(n.Host.IndexOfAny(new[]{'@','?','#'})>=0)throw new Exception("登录地址请去掉凭据、查询参数和片段。");
            n.OverrideNeed=need.SelectedIndex==0?null:(string)need.SelectedItem;
            if(n.User!=(e.User??"")||n.Host!=(e.Host??"")||n.Name!=e.Name||n.Requirement()!=e.Requirement())n.ResetResult();
            n.SetPassword(pass.Password);
            Save(n);edits.Finish();
        },green,"White");
        EditorFooter(bottom,save,dialog);
        dialog.Loaded+=(s,a)=>{if(template==null)name.Focus();else user.Focus();};
        dialog.Closed+=(s,a)=>pass.Clear();
        return dialog;
    }
}
