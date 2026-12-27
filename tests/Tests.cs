using System;
using System.IO;
using System.Linq;
using System.Windows;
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
        root.Measure(new Size(1170,770));root.Arrange(new Rect(0,0,1170,770));root.UpdateLayout();
        var target=new RenderTargetBitmap(1170,770,96,96,PixelFormats.Pbgra32);
        target.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
        using(var output=File.Create(file))encoder.Save(output);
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
