using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Reflection;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

internal static class Tests {
    static int checks;
    static void Check(bool condition,string title){
        if(!condition)throw new Exception(title);
        checks++;
    }
    static void Preview(Book book,string file){
        var window=new PortBook(book);
        var root=(FrameworkElement)window.Content;window.Content=null;
        ((System.Windows.Controls.Grid)root).Background=window.Background;
        root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,window.FontFamily);
        Render(root,file,1170,770);
    }
    internal static void Render(FrameworkElement root,string file,int width,int height){
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        target.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
        using(var output=File.Create(file))encoder.Save(output);
    }
    internal static IEnumerable<T> Find<T>(DependencyObject element) where T:DependencyObject{
        if(element is T)yield return (T)element;
        foreach(var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())
            foreach(var found in Find<T>(child))yield return found;
    }
    static void AccessTests(Book book,string folder){
        var app=new PortBook(book);
        var owner=new Window();
        var panel=new PortBook.AccessPanel(app,owner);
        Func<string,Button> button=label=>Find<Button>(panel.Root).SingleOrDefault(x=>Equals(x.Content,label));
        Action<string> click=label=>button(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> preview=name=>{
            panel.Root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
            Render(panel.Root,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),650,695);
        };
        Check(button("保存本机的申请文件")!=null&&button("打开新电脑的申请文件")==null,"start as new device");
        preview("request");
        click("我有授权文件，去导入");
        Check(button("选择授权文件并核对")!=null&&button("保存本机的申请文件")==null,"go directly to import");
        click("返回第一步，生成申请文件");
        click("这是原电脑，我来批准访问");
        Check(Find<TextBlock>(panel.Root).Any(x=>x.Text.Contains("本机还没有服务器")),"no servers hint");
        panel=new PortBook.AccessPanel(app,owner,null,true);
        Check(button("选择授权文件并核对")!=null,"import shortcut");
        var key=Path.Combine(folder,"example");
        var wire=new byte[51];wire[3]=11;wire[18]=32;
        Encoding.ASCII.GetBytes("ssh-ed25519").CopyTo(wire,4);
        var raw=Convert.ToBase64String(wire);
        var line="ssh-ed25519 "+raw;
        File.WriteAllText(key,"fixture");File.WriteAllText(key+".pub",line);
        File.WriteAllText(key+".hosts","alpha.example.com "+line);
        var server=new Entry{Id="one",Kind="服务器",Name="开发环境",Host="alpha.example.com",Port="22",User="demo",
            Key=key,Hosts=key+".hosts",HostPrint=Pairing.Print(raw),Fingerprint=Pairing.Print(raw)};
        var held=server.Copy();held.Id="two";held.Hold=true;held.Name="暂停环境";
        var hidden=server.Copy();hidden.Id="three";hidden.Archived=true;hidden.Name="已归档环境";
        book.Items.AddRange(new[]{server,held,hidden});
        var req=new DeviceRequest{Device="LAPTOP",Version="PB-REQUEST-1",PublicKey=raw};
        panel=new PortBook.AccessPanel(app,owner);
        Check(button("打开新电脑的申请文件")!=null&&!Find<CheckBox>(panel.Root).Any(),"review before selection");
        panel.ReviewRequest(req);
        var box=Find<CheckBox>(panel.Root).Single();
        Check(!button("请先勾选服务器").IsEnabled&&box.IsChecked==false,"no automatic grant");
        Check(Find<TextBlock>(panel.Root).Any(x=>x.Text.Contains(held.Name))&&!Find<TextBlock>(panel.Root).Any(x=>x.Text.Contains(hidden.Name)),"locked and archived servers");
        box.IsChecked=true;
        Check(button("核对并授权 1 台服务器，保存授权文件").IsEnabled,"selected server count");
        preview("approve");
        box.IsChecked=false;
        Check(!button("请先勾选服务器").IsEnabled,"uncheck all");
        held.Hold=false;
        panel=new PortBook.AccessPanel(app,owner,server);
        panel.ReviewRequest(req);
        Check(Find<CheckBox>(panel.Root).Count()==1&&!Find<TextBlock>(panel.Root).Any(x=>x.Text.Contains(held.Name)),"server context limited to one");
        Check(!File.Exists(book.PathName),"navigation did not persist data");
        book.Items.Clear();
    }
    [STAThread]
    static int Main(string[] args){
        string folder=Path.Combine(Path.GetTempPath(),"PortBook-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            var app=new Application();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                app.Resources=(ResourceDictionary)XamlReader.Load(stream);
            var book=new Book(Path.Combine(folder,"test.dat"));book.Load();
            Check(book.Items.Count==0&&!File.Exists(book.PathName),"blank install");
            Preview(book,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"first-use.png"));
            AccessTests(book,folder);
            PortBook.CatalogTests(folder,Check);
            var first=new Entry{Id=Guid.NewGuid().ToString("N"),Name="开发环境",Kind="服务器",User="demo",Port="2222",Host="alpha.example.com",DockerEnabled=true,Exclude="redis",Portal="https://example.com",TailName="studio",NoDue=true};
            var other=first.Copy();other.Id=Guid.NewGuid().ToString("N");other.Host="beta.example.org";other.Name="测试环境";other.Exclude=null;
            Book.Endpoint(first);Book.ValidateSettings(first);
            Check(first.OfficialSite()=="https://example.com/"&&NasRoute.Automatic(first),"per-server options");
            Check(Book.Address(first)=="[alpha.example.com]:2222","custom port");
            var bad=first.Copy();bad.Portal="file:///local";
            Check(bad.OfficialSite()==null,"provider protocol");
            Check(Book.CertName("*.example.net")&&!Book.CertName("*.*.example.org"),"certificate names");
            var state=new NasRoute.TailState{BackendState="Running",Self=new NasRoute.Device{UserID=5},Peer=new Dictionary<string,NasRoute.Device>()};
            var peer=new NasRoute.Device{HostName="studio",Online=true,UserID=5,TailscaleIPs=new[]{"100.64.0.1"}};
            state.Peer.Add("test",peer);
            Check(NasRoute.PeerAddress(state,"studio")=="100.64.0.1"&&NasRoute.PeerAddress(state,"other")==null,"named device");
            state.Peer.Add("duplicate",peer);Check(NasRoute.PeerAddress(state,"studio")==null,"ambiguous device");
            book.Put(first);book.Put(other);
            var a="web image:1 running web.example.com\ncache redis:6 running -";
            var b="web image:1 running web.example.org\ncache redis:6 running -";
            Check(book.MergeDocker(first,a)==1&&book.MergeDocker(other,b)==2,"per-server exclusions");
            var record=book.Items.Single(x=>x.SourceId==first.Id).Copy();
            var secret=Guid.NewGuid().ToString("N");record.SetPassword(secret);record.Host="https://custom.example.net/";record.ManualUrl=true;book.Put(record);
            book.MergeDocker(book.Items.Single(x=>x.Id==first.Id),a);
            book.Load();
            var after=book.Items.Single(x=>x.SourceId==first.Id);
            Check(after.RevealPassword()==secret&&after.Host==record.Host,"password and manual URL preserved");
            Check(!Encoding.UTF8.GetString(File.ReadAllBytes(book.PathName)).Contains(secret)&&!book.Calendar().Contains(secret),"protected records");
            book.MergeDocker(book.Items.Single(x=>x.Id==other.Id),"worker image:1 running -");
            Check(book.Items.Single(x=>x.Id==after.Id).ContainerState=="running","missing container isolated");
            Check(book.Items.Single(x=>x.SourceId==other.Id&&x.Container=="web").ContainerState=="missing","missing marked");
            var before=File.ReadAllBytes(book.PathName);
            bool rejected=false;
            try{book.MergeDocker(book.Items.Single(x=>x.Id==first.Id),"malformed");}
            catch(Exception){rejected=true;}
            Check(rejected&&before.SequenceEqual(File.ReadAllBytes(book.PathName)),"invalid input unchanged");
            var cert=new Entry{Id="test-cert",Name="示例证书",Kind="证书",CertDomain="*.example.net",SourceId=first.Id,Host="blog.example.net"};
            book.Put(cert);book.ShowCertificates(true);book.Load();
            Check(book.Items.Single(x=>x.Linked).SourceId==first.Id&&book.CertificatesEnabled,"certificate data source");
            Preview(book,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"servers.png"));
            return 0;
        }catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-error.log"),ex.ToString());return 1;}
        finally{
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks.txt"),checks.ToString());
            foreach(var path in Directory.GetFiles(folder))File.Delete(path);
            Directory.Delete(folder);
        }
    }
}

public partial class PortBook {
    internal static void CatalogTests(string folder,Action<bool,string> check){
        var data=new Book(Path.Combine(folder,"catalog.dat"));data.Load();
        Func<int,string> due=n=>DateTime.Today.AddDays(n).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        var host=new Entry{Kind="服务器",Id="a",Name="开发环境",Host="alpha.example.net",User="demo",Port="22",Due=due(30)};
        var other=host.Copy();other.Id="b";other.Host="beta.example.net";other.Due=due(31);
        var web=new Entry{Kind="账号密码",Name="站点管理",Host="https://web.example.net",Id="web",User="demo",SourceId=host.Id,Container="web",ContainerState="running",NoDue=true};
        var more=web.Copy();more.Id="more";more.SourceId=other.Id;
        var proxy=web.Copy();proxy.Id="agent";proxy.Name="代理服务";proxy.OverrideNeed="无需密码";
        var api=new Entry{Id="api",Name="接口",Kind="API",Due=due(0)};
        var expired=api.Copy();expired.Id="expired";expired.Due=due(-1);
        var unknown=api.Copy();unknown.Id="unknown";unknown.Due=null;
        var archived=api.Copy();archived.Id="archived";archived.Archived=true;
        var cert=new Entry{Id="ssl",Name="证书",Kind="证书",SourceId=host.Id,CertDomain="*.example.net",Host="app.example.net",Due=due(15)};
        data.Items.AddRange(new[]{host,other,web,more,proxy,api,expired,unknown,archived,cert});
        var app=new PortBook(data);
        Func<string,Button> button=label=>Tests.Find<Button>(app.view).Single(x=>Equals(x.Content,label)||
            x.Content is DockPanel&&((DockPanel)x.Content).Children.OfType<TextBlock>().Any(y=>y.Text==label));
        Action<string> click=label=>button(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Func<string,string> count=label=>((DockPanel)button(label).Content).Children.OfType<TextBlock>().First().Text;
        check(count("30 天内到期")=="02"&&count("已过期")=="01"&&count("待补日期")=="01","today through day thirty, hidden and archived excluded");
        click("30 天内到期");
        check(app.list.Children.Count==2&&app.chosen==host.Id,"filter keeps matching selection");
        click("30 天内到期");
        check(app.list.Children.Count==8,"repeat toggles filter");
        app.Navigate(1);
        check(count("30 天内到期")=="01"&&count("待补日期")=="00","per-category counts");
        app.search.Text="开发   ALPHA";
        check(app.list.Children.Count==1&&app.chosen==host.Id,"search across fields");
        click("已过期");
        check(app.list.Children.Count==0&&app.search.Text=="开发   ALPHA","empty filter retains query");
        click("清除全部筛选");
        check(app.filter==1&&!app.HasCriteria&&app.list.Children.Count==2,"reset keeps category");
        app.search.Text="alpha";
        click("30 天内到期");
        click("关联账号  2  →");
        check(Tests.Find<TextBlock>(app.summary).Any(x=>x.Text.Contains(host.Host)),"same name disambiguated");
        Tests.Find<Button>(app.summary).Single(x=>Equals(x.Content,"返回服务器")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(app.filter==1&&app.chosen==host.Id&&app.slice==Slice.Soon&&app.search.Text=="alpha","return restores server context");
        click("关联账号  2  →");
        check(app.list.Children.Count==2&&count("待补密码")=="01"&&app.sourceId==host.Id,"same name, separate server scopes");
        app.search.Text="开发 demo";
        click("待补密码");
        check(app.list.Children.Count==1&&app.chosen==web.Id&&app.search.Text=="开发 demo","password slice intersects text");
        var grid=(Grid)app.Content;app.Content=null;grid.Background=app.Background;
        grid.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"catalog.png"),970,660);
        var saved=web.Copy();saved.SetPassword(Guid.NewGuid().ToString("N"));app.Save(saved);
        check(app.chosen==null&&app.sourceId==host.Id&&app.slice==Slice.Missing&&app.search.Text=="开发 demo","save keeps outstanding queue");
        click("已存密码");
        check(app.chosen==web.Id&&app.list.Children.Count==1,"saved entry found");
        app.search.Text=saved.RevealPassword();
        check(app.list.Children.Count==0,"password never searched");
        app.Navigate(1,host.Id);data.ShowCertificates(true);app.Refresh();
        click("关联证书  1  →");
        check(app.chosen==cert.Id&&app.filter==2&&count("30 天内到期")=="01","linked certificates");
        app.Navigate(5);
        check(app.chosen==archived.Id&&app.list.Children.Count==1,"archive separate");
    }
}
