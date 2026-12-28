using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;

[assembly:AssemblyTitle("PortBook")]
[assembly:AssemblyProduct("PortBook Community")]
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:AssemblyFileVersion("1.1.0.0")]

public partial class Book {
    public static bool CertName(string name){
        return !String.IsNullOrWhiteSpace(name)&&ValidHost(name.StartsWith("*.")?name.Substring(2):name);
    }
    public static void ValidateSettings(Entry e){
        if(!String.IsNullOrEmpty(e.Portal)&&e.OfficialSite()==null)
            throw new ArgumentException("官网请使用 HTTPS 地址，不含登录信息、参数或片段。");
        if(!String.IsNullOrEmpty(e.TailAddress)&&!TailIp(e.TailAddress))
            throw new ArgumentException("请输入 Tailscale 专网 IPv4 地址。");
        if(!String.IsNullOrEmpty(e.TailName)&&!ValidHost(e.TailName))
            throw new ArgumentException("请填写 Tailscale 设备名。");
        if(!String.IsNullOrEmpty(e.TailName)&&!String.IsNullOrEmpty(e.TailAddress))
            throw new ArgumentException("Tailscale 地址和设备名任选一个即可。");
        foreach(var path in new[]{e.WebRoot,e.CertDb}){
            if(!String.IsNullOrEmpty(path)&&(!path.StartsWith("/")||path.Split('/').Contains("..")||path.Length>1024||path.Any(Char.IsControl)))
                throw new ArgumentException("请使用服务器上的绝对路径，不包含上级目录引用。");
        }
    }
}

public partial class PortBook {
    Window Editor(string title,Entry server,out StackPanel pane){
        var dialog=new Window{Owner=this,Title=title,Width=Math.Min(570,Width),Height=Math.Min(715,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint(pale),FontFamily=FontFamily,ShowInTaskbar=false};
        pane=new StackPanel{Margin=new Thickness(24,18,24,24)};
        dialog.Content=Scroll(pane);
        Add(pane,T(server.Name,21,ink,true));
        Add(pane,T(server.User+"@"+Book.Address(server),12,muted),5);
        return dialog;
    }
    static TextBox Option(Panel panel,string label,string value){
        Add(panel,T(label,13,muted),11);
        var field=new TextBox{Text=value??""};Add(panel,field,4);return field;
    }
    void Settings(Entry server){
        StackPanel form;
        var dialog=Editor("配置服务与连接",server,out form);
        var portal=Option(form,"服务商官网或控制台 · HTTPS",server.Portal);
        Add(form,FormSection("备用连接","laptop"),17);
        Add(form,T("选填一项。主地址不可用时，用同一 SSH 端口和主机指纹验证备用地址。",12,muted),5);
        var address=Option(form,"Tailscale IPv4",server.TailAddress);
        var device=Option(form,"或填写同账号的设备名",server.TailName);
        Add(form,FormSection("Linux 服务","server"),16);
        Add(form,T("按需启用。手动同步需要 Python 3 和相应的读取权限。",12,muted),4);
        var docker=new CheckBox{Content="启用 Docker 同步",IsChecked=server.DockerEnabled};
        Add(form,docker,14);
        var details=new StackPanel();Add(form,details);
        var root=Option(details,"1Panel 网站目录 · 留空仅同步容器",server.WebRoot);
        var exclude=Option(details,"忽略的容器名或镜像短名 · 逗号分隔",server.Exclude);
        Action update=()=>details.Visibility=docker.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
        docker.Click+=(s,a)=>update();update();
        var db=Option(form,"CertD SQLite 文件绝对路径 · 留空关闭同步",server.CertDb);
        var edits=new PendingEdits(dialog,portal,address,device,docker,root,exclude,db);
        var buttons=Row();Add(form,buttons,18);
        var save=B("保存设置",()=>{
            var n=server.Copy();
            n.Portal=portal.Text.Trim();n.TailAddress=address.Text.Trim();n.TailName=device.Text.Trim();
            n.DockerEnabled=docker.IsChecked==true;n.WebRoot=root.Text.Trim();
            n.Exclude=exclude.Text.Trim();n.CertDb=db.Text.Trim();
            Book.ValidateSettings(n);
            Save(n);edits.Finish();
        },green,"White");
        EditorFooter(buttons,save,dialog);dialog.ShowDialog();
    }
    void LinkCertificate(Entry server){
        StackPanel form;
        var dialog=Editor("关联 CertD 证书",server,out form);
        dialog.Height=Math.Min(430,SystemParameters.WorkArea.Height);
        Add(form,T("每条记录关联本机 CertD 仓库中的一个域名。可重复添加不同证书。",13,muted),15);
        var domain=Option(form,"仓库域名，例如 *.example.com",null);
        var site=Option(form,"实际 HTTPS 检查域名，例如 www.example.com",null);
        var edits=new PendingEdits(dialog,domain,site);
        var row=Row();Add(form,row,18);
        var save=B("关联证书",()=>{
            string d=domain.Text.Trim().ToLowerInvariant(),h=site.Text.Trim().ToLowerInvariant();
            if(!Book.CertName(d)||!Book.ValidHost(h))throw new Exception("请检查域名，HTTPS 检查需要具体主机名。");
            var entry=book.Items.FirstOrDefault(x=>x.Linked&&x.SourceId==server.Id&&x.CertDomain==d);
            if(entry!=null&&entry.Archived)throw new Exception("该关联已归档，请先恢复。");
            if(entry==null)entry=new Entry{Kind="证书",Id=Guid.NewGuid().ToString("N"),SourceId=server.Id,
                Name=d,Host=h,CertDomain=d,Provider="CertD",Role=server.Name};
            else if(entry.Host!=h)throw new Exception("该证书已关联。请在证书详情编辑检查域名。");
            book.ShowCertificates(true);certSwitch.IsChecked=true;book.Put(entry);
            Navigate(2,entry.Id);edits.Finish();
            status.Text="已关联。点击「同步状态」读取证书。";
        },green,"White");
        EditorFooter(row,save,dialog);dialog.ShowDialog();
    }
}
