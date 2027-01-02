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
    static void GuideTests(string folder){
        var data=new Book(Path.Combine(folder,"guide.dat"));data.Load();
        var host=new PortBook(data);
        Action selected=null;
        int exits=0;
        Action<Action> exit=action=>{selected=action;exits++;};
        var view=host.GuideContent(exit);
        Func<string,bool> has=text=>Find<TextBlock>(view).Any(t=>t.Text.Contains(text));
        Action<string> click=text=>Find<Button>(view).Single(b=>Equals(b.Content,text)||
            (b.Content is DependencyObject&&Find<TextBlock>((DependencyObject)b.Content).Any(t=>t.Text==text)))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> render=name=>{
            view.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,host.FontFamily);
            Render(view,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),630,526);
        };
        Check(host.GuidePending&&has("记录一台服务器")&&has("保存网站或应用账号"),"first launch choices");
        render("guide");
        click("下一步  →");
        render("guide-daily");
        view.Measure(new Size(490,365));view.Arrange(new Rect(0,0,490,365));view.UpdateLayout();
        var scroller=Find<ScrollViewer>(view).Single();
        var next=Find<Button>(view).Single(b=>Equals(b.Content,"下一步  →"));
        var pt=next.TranslatePoint(new Point(next.ActualWidth,next.ActualHeight),view);
        Check(scroller.ScrollableHeight>0&&scroller.ViewportHeight>0&&pt.Y<=365&&pt.X<=490,"small guide keeps footer visible");
        Check(has("Ctrl + F")&&has("同步 Docker"),"guide daily tasks");
        click("上一步");click("03    备份与换机");
        Check(has("先授权再恢复")&&has("资产备份不包含")&&has("验证与恢复"),"guide restore scope");
        render("guide-transfer");
        click("完成");
        Check(exits==1&&selected==null&&host.GuidePending,"guide completion without action");
        host.RememberGuide();
        Check(!new PortBook(data).GuidePending&&!File.Exists(data.PathName),"guide preference independent of book");
        data.Put(new Entry{Id="one",Name="hidden-name",Kind="服务器",User="hidden-user",Notes="hidden-note",NoDue=true});
        data.Put(new Entry{Id="two",Kind="账号密码",Name="hidden-account",Archived=true,NoDue=true});
        data.Put(new Entry{Id="three",Kind="证书",Name="hidden-cert",Archived=true});
        var bytes=File.ReadAllBytes(data.PathName);
        host=new PortBook(data);
        view=host.GuideContent(exit);
        render("guide-local");
        Check(has("保存 3 条")&&has("首页显示 1 条")&&has("已归档 1 条")&&has("隐藏证书 1 条")&&!has("hidden-"),"guide aggregate only");
        click("跳过指引");
        Check(exits==2&&selected==null,"guide skip");
        click("看账号  →");
        Check(exits==3&&selected!=null,"guide opens account directory on request");
        selected();
        Check(Find<TextBox>(host).Any(t=>t.IsVisible||t.Visibility==Visibility.Visible)&&Find<TextBlock>(host).Any(t=>t.Text=="账号密码"),"guide account navigation");
        click("02    日常管理");click("试试搜索  →");selected();
        Check(Find<TextBox>(host).Any(t=>t.Text==""),"guide search navigation");
        host.RememberGuide();
        Check(!host.GuidePending&&bytes.SequenceEqual(File.ReadAllBytes(data.PathName)),"guide restart and actions preserve ledger");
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
    static void RestorePlanTests(string folder){
        var local=new Book(Path.Combine(folder,"merge.dat"));local.Load();
        var server=new Entry{Id="one",Kind="服务器",Name="样例",Host="demo.example.org",Port="22",User="demo"};
        var child=new Entry{Id="two",Kind="账号密码",Name="示例应用",NoDue=true,SourceId=server.Id,Container="app"};
        var more=server.Copy();more.Id="three";more.Host="other.example.org";
        var rows=new List<Entry>{server,child,more};
        var plan=new RestorePlan(local,rows);
        Check(plan.Pending.Count==3&&plan.Total==3&&local.Items.Count==0,"restore preview only");
        var existing=server.Copy();existing.Name="本机别名";local.Put(existing);
        Check(!plan.Current(local),"outdated preview rejected");
        plan=new RestorePlan(local,rows);
        Check(plan.Existing==1&&plan.Pending.Count==2&&plan.Blocked==0,"keep existing and add linked items");
        existing=existing.Copy();existing.Port="2022";local.Put(existing);
        plan=new RestorePlan(local,rows);
        Check(plan.Blocked==2&&plan.Pending.Single().Id==more.Id,"conflicting endpoint blocks linked items");
        bool orphan=false;
        try{new RestorePlan(local,new List<Entry>{child});}catch(InvalidDataException){orphan=true;}
        Check(orphan,"reject missing parent");
        bool duplicate=false;
        try{new RestorePlan(local,new List<Entry>{server,server.Copy()});}catch(InvalidDataException){duplicate=true;}
        Check(duplicate,"reject duplicate record identifiers");
        var imported=new Book(Path.Combine(folder,"destination.dat"));imported.Load();
        imported.Items.AddRange(rows);
        var repeat=new RestorePlan(imported,rows);
        Check(repeat.Existing==rows.Count&&repeat.Pending.Count==0,"idempotent plan");
    }
    static void BackupFileTests(string folder,Book demo){
        var target=new Book(Path.Combine(folder,"imported.dat"));target.Load();
        var server=demo.Items.First(x=>x.Server).Copy();
        server.Key=Guid.NewGuid().ToString("N");server.Hosts=Guid.NewGuid().ToString("N");
        server.Fingerprint=Guid.NewGuid().ToString("N");server.Notes=Guid.NewGuid().ToString("N");
        var api=new Entry{Id="api",Kind="API",Host="https://api.example.org",Name="测试接口",Secret=Guid.NewGuid().ToString("N"),Archived=true};
        var rows=demo.Items.Where(e=>e.Id!=server.Id).Concat(new[]{server,api}).ToList();
        var sample=BackupData.Capture(rows);
        var activePair=server.Copy();
        activePair.Name="已在本机配对";
        var paired=new Book(Path.Combine(folder,"paired.dat"));paired.Load();paired.Put(activePair);
        paired.ApplyRestore(new RestorePlan(paired,sample.Rows));paired.Load();
        var kept=paired.Items.Single(x=>x.Id==server.Id);
        Check(kept.Name==activePair.Name&&kept.Key==activePair.Key&&kept.Hosts==activePair.Hosts&&
            paired.Items.Any(e=>e.SourceId==kept.Id),"restore after pairing keeps local SSH settings");
        Check(sample.Rows.All(e=>e.Secret==null&&e.Key==null&&e.Hosts==null&&e.Notes==null&&e.Fingerprint==null),"portable fields excluded");
        Check(!String.IsNullOrEmpty(api.Secret)&&server.Key!=null,"capture leaves originals untouched");
        var phrase=Guid.NewGuid().ToString("N")+"测试";
        var file=Path.Combine(folder,"test.pbbackup");
        var another=Path.Combine(folder,"again.pbbackup");
        BackupFile.Write(file,phrase,sample);BackupFile.Write(another,phrase,sample);
        var bytes=File.ReadAllBytes(file);
        Check(!bytes.SequenceEqual(File.ReadAllBytes(another)),"fresh salt and nonce");
        Check(!Encoding.UTF8.GetString(bytes).Contains(server.Host),"no readable metadata");
        var copy=BackupFile.Read(file,phrase);
        Check(copy.Rows.Count==rows.Count&&copy.Rows.Single(e=>e.Id==api.Id).Archived,"round trip including archive");
        Check(copy.Rows.Single(e=>e.Linked).SourceId==server.Id,"certificate relationship restored");
        PortBook.BackupPreviewTests(demo,target,copy,Check);
        Action<string,Action> rejects=(name,action)=>{
            bool failed=false;try{action();}catch(Exception){failed=true;}
            Check(failed,name);
        };
        rejects("weak phrase",()=>BackupFile.RequirePhrase("short"));
        var unsafeData=BackupData.Capture(rows);
        unsafeData.Rows[0].Key=Guid.NewGuid().ToString("N");
        rejects("unexpected key metadata rejected",()=>unsafeData.Validate());
        unsafeData.Rows[0].Key=null;unsafeData.Rows[0].Secret=Guid.NewGuid().ToString("N");
        rejects("unexpected secret rejected",()=>unsafeData.Validate());
        rejects("wrong phrase",()=>BackupFile.Read(file,Guid.NewGuid().ToString("N")));
        rejects("no file overwrite",()=>BackupFile.Write(file,phrase,sample));
        Check(File.ReadAllBytes(file).SequenceEqual(bytes),"existing file preserved");
        bytes[bytes.Length-1]^=1;File.WriteAllBytes(another,bytes);
        rejects("altered file rejected",()=>BackupFile.Read(another,phrase));
        File.WriteAllBytes(another,bytes.Take(45).ToArray());
        rejects("truncated file rejected",()=>BackupFile.Read(another,phrase));
        Check(!File.Exists(target.PathName),"validation never writes book");
        var plan=new RestorePlan(target,copy.Rows);
        target.ApplyRestore(plan);target.Load();
        Check(target.Items.Count==rows.Count&&target.Items.All(x=>x.Secret==null),"local restore");
        var original=File.ReadAllBytes(target.PathName);
        rejects("cannot reapply old plan",()=>target.ApplyRestore(plan));
        Check(original.SequenceEqual(File.ReadAllBytes(target.PathName)),"stale plan unchanged");
    }
    [STAThread]
    static int Main(string[] args){
        string folder=Path.Combine(Path.GetTempPath(),"PortBook-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            var app=new Application();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                app.Resources=(ResourceDictionary)XamlReader.Load(stream);
            Appearance.Apply(new DesktopOptions());
            if(args.Length==1&&args[0]=="--tray-smoke"){
                app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                string temp=Path.Combine(folder,"locked.dat");
                File.WriteAllBytes(temp,new byte[]{7,8,9});
                bool locked=false;
                Exception issue=null;
                using(var host=new PortBook.DesktopHost(app,temp,Guid.NewGuid().ToString("N"))){
                    var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
                    timer.Tick+=(sender,tick)=>{
                        timer.Stop();
                        try{locked=host.CheckLifecycle(folder,Check);}
                        catch(Exception ex){issue=ex;}
                        finally{app.Shutdown();}
                    };
                    timer.Start();host.Start(true);
                }
                if(issue!=null)throw issue;
                Check(locked&&File.ReadAllBytes(temp).SequenceEqual(new byte[]{7,8,9}),"locked tray boot and shutdown with unreadable ledger");
                return 0;
            }
            var book=new Book(Path.Combine(folder,"test.dat"));book.Load();
            Check(book.Items.Count==0&&!File.Exists(book.PathName),"blank install");
            GuideTests(folder);
            Preview(book,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"first-use.png"));
            AccessTests(book,folder);
            PortBook.CatalogTests(folder,Check);
            PortBook.OverviewTests(folder,Check);
            PortBook.ShortcutTests(folder,Check);
            PortBook.OrganizationTests(folder,Check);
            PortBook.DesktopTests(folder,Check);
            PortBook.AppearanceTests(folder,Check);
            PortBook.LiveThemeTests(folder,Check);
            PortBook.InterfaceTests(folder,Check);
            PortBook.ReleaseTests(folder,Check);
            PortBook.SecurityTests(folder,Check);
            RestorePlanTests(folder);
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
            BackupFileTests(folder,book);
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
    internal static void BackupPreviewTests(Book data,Book target,BackupData sample,Action<bool,string> check){
        var app=new PortBook(data);
        var dialog=new Window();
        var panel=new BackupPanel(app,dialog,false);
        var root=panel.Root;
        root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        var frame=new Border{Child=root,Background=Paint(pale)};
        Action<string> render=name=>Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),615,680);
        render("backup");
        var fields=Tests.Find<PasswordBox>(root).ToList();
        check(fields.Count==2,"backup passphrase confirmation");
        fields[0].Password=Guid.NewGuid().ToString("N");
        Tests.Find<Button>(root).Single(x=>Equals(x.Content,"验证与恢复")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(fields[0].SecurePassword.Length==0&&Tests.Find<PasswordBox>(root).Count()==1,"clear fields on tab switch");
        render("backup-open");
        panel.Preview(sample,new RestorePlan(target,sample.Rows));
        check(Tests.Find<TextBlock>(root).Any(x=>x.Text.Contains("台服务器需在本机配置 SSH")),"show missing SSH setup");
        render("backup-review");
        check(Tests.Find<TextBlock>(root).Any(x=>x.Text.Contains("尚未更改")),"preview is read only");
    }
    internal static void InterfaceTests(string folder,Action<bool,string> check){
        var data=new Book(Path.Combine(folder,"interface.dat"));data.Load();
        var first=new Entry{Kind="服务器",Id="first",Name="开发环境",User="demo",Host="alpha.example.com",Port="22",Provider="示例云",Price="120 元",Cycle="年付",Due="2030-06-30",Role="应用服务"};
        var last=first.Copy();last.Id="last";last.Name="测试环境";last.Host="beta.example.com";
        data.Items.AddRange(new[]{first,last});
        var app=new PortBook(data);
        app.SelectResult(1);check(app.chosen==null,"home ignores arrow navigation");
        app.Navigate(1);app.search.Text="环境";
        app.SelectResult(1);app.SelectResult(1);
        check(app.chosen==last.Id&&app.search.Text=="环境","keyboard end of results");
        app.SelectResult(-1);app.SelectResult(-1);check(app.chosen==first.Id,"keyboard start of results");
        app.search.Text="没有结果";app.SelectResult(1);check(app.chosen==null,"no phantom selection");
        app.search.Clear();
        var disclosure=Tests.Find<Expander>(app.view).Single();
        check(!Tests.Find<Button>(app.view).Single(x=>Equals(x.Content,"打开 SSH")).IsEnabled,"missing key prevents dead action");
        check(!disclosure.IsExpanded&&Tests.Find<TextBlock>(app.view).Any(t=>t.Text.Contains("请选择")||t.Text.Contains("请在「编辑」")),"key details collapsed but repair hint visible");
        Action<Window,string,int,int> preview=(window,name,w,h)=>{
            var root=(FrameworkElement)window.Content;window.Content=null;
            var frame=new Border{Child=root,Background=window.Background};
            frame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,window.FontFamily);
            Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),w,h);
        };
        var editor=app.AssetEditor(first,true);
        var date=Tests.Find<Button>(editor).Single(b=>Equals(b.Content,"选日期"));
        var never=Tests.Find<CheckBox>(editor).Single();
        check(date.IsEnabled,"date picker available");
        never.IsChecked=true;check(!date.IsEnabled,"no due disables picker");
        never.IsChecked=false;check(date.IsEnabled,"picker restored");
        preview(editor,"renewal",574,540);
        var linked=new Entry{Id="cert",Kind="证书",SourceId="first",CertDomain="*.example.org",Certd=new CertdReport(),Name="网站证书",Host="demo.example.org"};
        var locked=app.AssetEditor(linked,false);
        check(!Tests.Find<Button>(locked).Single(x=>Equals(x.Content,"选日期")).IsEnabled,"linked date remains read-only");
        var form=app.AssetEditor(null,false);
        var kind=Tests.Find<ComboBox>(form).First(x=>x.Items.Contains("API"));
        kind.SelectedItem="API";
        check(Tests.Find<TextBlock>(form).Any(x=>x.Text.StartsWith("API 基础网址")),"contextual address field");
        kind.SelectedItem="服务器";
        check(Tests.Find<TextBlock>(form).Any(x=>x.Text.StartsWith("服务器地址")),"server address field");
        preview(form,"asset-editor",580,690);
        var account=app.AccountEditor(null,"示例应用");
        check(Tests.Find<PasswordBox>(account).Single().SecurePassword.Length==0,"blank password");
        preview(account,"account-editor",520,698);
        TextBlock hint;StackPanel row;
        var gate=UnlockView(out hint,out row);
        Add(row,B("使用 Windows Hello",()=>{},accent,navy));Add(row,B("退出",()=>{},"#244457","White"));
        preview(gate,"lock",425,298);
        preview(app,"detail",1170,780);
        PopupTests(data,check);
        check(!File.Exists(data.PathName),"previews do not write records");
    }
    internal static void ReleaseTests(string folder,Action<bool,string> check){
        var book=new Book(Path.Combine(folder,"launch.dat"));book.Load();
        var app=new PortBook(book);
        check(Edition=="v"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3),"version follows assembly");
        int clicked=-1;
        var options=app.CreationChoices(n=>clicked=n);
        var links=Tests.Find<Button>(options).ToList();
        check(links.Select(b=>(int)b.Tag).SequenceEqual(new[]{1,Accounts,3}),"hidden certificates cannot be created by accident");
        foreach(var button in links){
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(clicked==(int)button.Tag&&!String.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(button)),"choice dispatch and accessible name");
        }
        book.ShowCertificates(true);
        check(Tests.Find<Button>(app.CreationChoices(n=>clicked=n)).Count()==4,"four visible asset choices");
        foreach(int category in new[]{1,3,2}){
            var editor=app.AssetEditor(null,false,app.filters[category]);
            check(Equals(Tests.Find<ComboBox>(editor).First().SelectedItem,app.filters[category]),"explicit asset type");
        }
        check(!app.TypedDirectory&&!File.Exists(book.PathName),"chooser does not save or navigate");
        var panel=new DesktopPanel(app,new DesktopOptions(),true,false,true,false,()=>{},(o,b)=>{});
        panel.ShowHelp();
        var help=Tests.Find<TextBlock>(panel.Root).Select(t=>t.Text).ToList();
        check(help.Contains("Ctrl + K")&&help.Any(t=>t.Contains("资产备份不含密码"))&&help.Any(t=>t.Contains(Edition)),"offline help and version");
        panel.Tab(false);panel.keep.IsChecked=true;panel.ShowHelp();panel.Tab(false);
        check(panel.keep.IsChecked==true,"help does not clear other settings");
        panel.ShowHelp();
        panel.Dialog.Content=null;
        var surface=new Border{Child=panel.Root,Background=Paint(pale)};
        surface.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(surface,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"help.png"),580,640);
        foreach(int category in new[]{1,Accounts,2,3,0,4,5,Favorites,Recent}){
            app.Navigate(category);
            check(app.TypedDirectory==(category==1||category==Accounts||category==2||category==3),"new record routing "+category);
        }
        app.Navigate(4);
        check(Tests.Find<TextBlock>(app.view).Any(t=>t.Text=="目前没有待处理事项"),"empty tasks describe success");
        app.Navigate(5);
        check(Tests.Find<TextBlock>(app.view).Any(t=>t.Text=="还没有归档记录"),"empty archive explains restore");
        app.Navigate(3,null,null,Slice.Soon);app.search.Text="Demo";
        var due=new Entry{Kind="API",Name="Demo",Id="demo",Due=DesktopOptions.Day(DateTime.Today)};
        book.Items.Add(due);app.renderedDay=DateTime.Today.AddDays(-1);app.RefreshDate();
        check(app.chosen==due.Id&&app.slice==Slice.Soon&&app.search.Text=="Demo","midnight updates filtered directory and retains criteria");
        book.Items.Clear();
        Appearance.Apply(1,2,true);
        var dark=new PortBook(book);var view=(Grid)dark.Content;dark.Content=null;
        view.Background=dark.Background;
        view.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,dark.FontFamily);
        Tests.Render(view,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"welcome-dark.png"),1080,740);
        Tests.Render(view,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"welcome-small.png"),940,570);
        Appearance.Apply(0,0,false);
        var old=Application.Current.ShutdownMode;
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var dialog=new Window{Left=-30000,Top=-30000,ShowInTaskbar=false,ShowActivated=false,Opacity=0};
        int prompts=0;
        var text=new TextBox{Text="initial"};var toggle=new CheckBox{IsChecked=true};
        var choice=new ComboBox{ItemsSource=new[]{"A","B"},SelectedIndex=1};
        var secret=new PasswordBox();
        var guard=new PendingEdits(dialog,text,toggle,choice,secret);
        guard.ConfirmDiscard=()=>{prompts++;return false;};
        try{
            dialog.Show();dialog.UpdateLayout();
            check(!guard.Changed,"initial fields clean");
            text.Text="changed";dialog.Close();
            check(prompts==1&&dialog.IsVisible&&text.Text=="changed","decline discard retains editor and values");
            text.Text="initial";check(!guard.Changed,"restoring text removes warning");
            choice.SelectedIndex=0;check(guard.Changed,"combo-only change");
            choice.SelectedIndex=1;toggle.IsChecked=false;check(guard.Changed,"checkbox-only change");
            toggle.IsChecked=true;secret.Password=Guid.NewGuid().ToString("N");check(guard.Changed,"password-only change");
            secret.Clear();check(!guard.Changed,"clearing blank password resets warning");
            toggle.IsChecked=false;guard.Finish();
            check(!dialog.IsVisible&&prompts==1,"save closes once without discard");
            var account=app.AccountEditor(null,null);
            account.WindowStartupLocation=WindowStartupLocation.Manual;account.Left=-30000;account.Top=-30000;
            account.ShowActivated=false;account.Opacity=0;account.Show();
            Tests.Find<TextBox>(account).First().Text="示例应用";
            Tests.Find<Button>(account).Single(b=>Equals(b.Content,"保存账号")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            book.Load();
            check(!account.IsVisible&&book.Items.Single().Name=="示例应用","save through account form without discard");
        }finally{
            if(dialog.IsVisible)guard.Finish();
            Application.Current.ShutdownMode=old;
        }
    }
    static void PopupTests(Book data,Action<bool,string> check){
        var old=Application.Current.ShutdownMode;
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var host=new PortBook(data);
        var dialog=host.AssetEditor(null,false);
        dialog.ShowInTaskbar=false;dialog.ShowActivated=false;
        dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-26000;dialog.Top=-26000;
        dialog.Opacity=0;
        try{
            dialog.Show();dialog.UpdateLayout();
            var combo=Tests.Find<ComboBox>(dialog).First(x=>x.Items.Contains("API"));
            combo.IsDropDownOpen=true;dialog.UpdateLayout();
            var menu=(System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup",combo);
            check(menu.IsOpen&&menu.Child!=null,"dropdown opens");
            check(combo.ItemContainerGenerator.ContainerFromIndex(0)!=null,"dropdown items are rendered");
            combo.SelectedIndex=1;combo.IsDropDownOpen=false;dialog.UpdateLayout();
            check((string)combo.SelectedItem=="API"&&!menu.IsOpen,"dropdown closes with selection");
            var date=Tests.Find<Button>(dialog).Single(b=>Equals(b.Content,"选日期"));
            var input=Tests.Find<TextBox>((DockPanel)date.Parent).Single();
            input.Text="2030-06-30";
            date.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var calendar=PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
                .SelectMany(x=>Visuals<System.Windows.Controls.Calendar>(x.RootVisual)).First();
            check(calendar.SelectedDate==new DateTime(2030,6,30),"picker opens at recorded date");
            calendar.SelectedDate=new DateTime(2032,2,29);
            Tests.Find<Button>((StackPanel)calendar.Parent).Single(x=>Equals(x.Content,"使用所选日期")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(input.Text=="2032-02-29","picker confirms leap date");
            input.Clear();combo.SelectedIndex=0;
            var submit=Tests.Find<Button>(dialog).Single(x=>Equals(x.Content,"保存记录"));
            check(submit.ToolTip!=null&&submit.IsEnabled,"editor save command available");
        }finally{
            dialog.Close();Application.Current.ShutdownMode=old;
        }
    }
    static IEnumerable<T> Visuals<T>(DependencyObject root) where T:DependencyObject{
        if(root==null)yield break;
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var item in Visuals<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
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
        app.Navigate(0);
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
    internal static void SecurityTests(string folder,Action<bool,string> check){
        string path=Path.Combine(folder,"safety.dat");
        var book=new Book(path);book.Load();
        var store=new DesktopStore(path);
        var defaults=store.Current;
        check(!AcceptSecret(true,false,2,2,false)&&AcceptSecret(true,true,2,2,false),"required verification rejects cancel");
        check(!AcceptSecret(true,true,2,3,false)&&!AcceptSecret(false,false,2,2,true),"locked and stale attempts never reveal or copy");
        check(AcceptSecret(false,false,2,2,false),"default policy keeps confirmation flow");
        check(!defaults.IdleLock&&!defaults.SessionLock&&!defaults.VerifyView&&!defaults.VerifyCopy&&
            !defaults.PrivateClipboard&&!defaults.ProtectApi&&!book.ProtectedApi,"security upgrades off by default");
        check(!defaults.ReducesProtection(new DesktopOptions{VerifyCopy=true,SessionLock=true}),"enabling options needs no additional approval");
        check(new DesktopOptions{IdleLock=true}.ReducesProtection(new DesktopOptions{IdleLock=true,IdleMinutes=30})&&
            new DesktopOptions{PrivateClipboard=true}.ReducesProtection(new DesktopOptions{PrivateClipboard=true,ClearSeconds=120}),"longer timeouts require verification");
        foreach(var enabled in new[]{new DesktopOptions{IdleLock=true},new DesktopOptions{SessionLock=true},
            new DesktopOptions{VerifyView=true},new DesktopOptions{VerifyCopy=true},new DesktopOptions{PrivateClipboard=true},new DesktopOptions{ProtectApi=true}})
            check(enabled.ReducesProtection(defaults)&&!enabled.ReducesProtection(enabled.Copy()),"disabling a single protection needs verification");
        File.WriteAllBytes(path+".desktop",Book.Seal("{\"Hue\":2,\"Mode\":1,\"Days\":14}"));
        store=new DesktopStore(path);
        check(!store.Unavailable&&store.Current.Hue==2&&store.Current.Days==14&&store.Current.IdleMinutes==5&&store.Current.ClearSeconds==30,"v1 preferences retained");
        string original=Guid.NewGuid().ToString("N"),second=Guid.NewGuid().ToString("N"),pass=Guid.NewGuid().ToString("N");
        var account=new Entry{Id="account",Name="Demo",Kind="账号密码",NoDue=true};
        account.SetPassword(pass);book.Put(account);
        var item=new Entry{Id="active",Kind="API",Name="Example",Secret=original,NoDue=true};
        book.Put(item);
        book.Put(new Entry{Id="other",Kind="API",Name="Earlier",Secret=second,Archived=true,NoDue=true});
        book.Put(new Entry{Id="empty",Kind="API",Name="Empty",NoDue=true});
        var old=File.ReadAllBytes(path);
        var app=new PortBook(book);
        Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        DesktopOptions result=null;
        var ui=new DesktopPanel(app,store.Current,false,false,false,false,()=>{},(o,b)=>result=o);
        ui.ShowSecurity();
        check(!ui.idleDelay.IsEnabled&&!ui.clearDelay.IsEnabled&&ui.protectApi.IsChecked==false,"secondary controls initially off");
        ui.idle.IsChecked=ui.session.IsChecked=ui.verifyView.IsChecked=ui.verifyCopy.IsChecked=true;
        ui.privateClip.IsChecked=ui.protectApi.IsChecked=true;
        ui.idleDelay.SelectedIndex=3;ui.clearDelay.SelectedIndex=2;
        ui.Tab(true);ui.ShowSecurity();
        check(ui.idleDelay.IsEnabled&&ui.clearDelay.IsEnabled&&result==null&&old.SequenceEqual(File.ReadAllBytes(path)),"preview never converts the ledger");
        click(ui.save);
        check(result!=null&&result.IdleLock&&result.SessionLock&&result.VerifyView&&result.VerifyCopy&&result.PrivateClipboard&&
            result.IdleMinutes==10&&result.ClearSeconds==60&&result.ProtectApi,"six independent preferences captured");
        ui.Dialog.Content=null;
        var frame=new Border{Child=ui.Root,Background=Paint(pale)};
        frame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"security.png"),582,645);
        Appearance.Apply(1,2,true);
        var sample=new DesktopPanel(app,defaults,true,false,true,false,()=>{},(o,b)=>{});
        sample.ShowSecurity();sample.Dialog.Content=null;
        var darkFrame=new Border{Child=sample.Root,Background=Paint(pale)};
        darkFrame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(darkFrame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"security-default.png"),580,715);
        Tests.Render(darkFrame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"security-small.png"),415,430);
        Appearance.Apply(0,0,false);
        DesktopHost.SavePreferences(store,book,result);
        check(book.ProtectedApi&&book.Items.Where(x=>x.Api).All(x=>x.ApiWrapped),"wrapped after save including archives");
        check(File.ReadAllBytes(path+".previous").SequenceEqual(old),"conversion retains encrypted prior ledger");
        var inside=Book.Open(File.ReadAllBytes(path));
        check(!inside.Contains(original)&&!inside.Contains(second)&&!inside.Contains(pass),"no raw API values inside protected envelope");
        var again=new Book(path);again.Load();
        var prefs=new DesktopStore(path);
        check(prefs.Current.IdleMinutes==10&&prefs.Current.SessionLock&&prefs.Current.VerifyView&&prefs.Current.VerifyCopy&&
            prefs.Current.PrivateClipboard&&prefs.Current.ClearSeconds==60,"saved security switches survive restart");
        check(again.ProtectedApi&&again.Items[1].ApiValue()==original&&again.Items[2].ApiValue()==second&&
            again.Items[0].RevealPassword()==pass&&again.Items[3].Secret==null,"round trip and empty fields");
        var backup=BackupData.Capture(again.Items);
        check(backup.Rows.All(e=>e.Secret==null),"backup never includes individually protected values");
        var edited=again.Items[1].Copy();edited.Name="Updated";again.Put(edited);
        again.Load();check(again.Items[1].ApiValue()==original,"editing other fields retains wrapped API value");
        var change=again.Items[1].Copy();
        string replacement=Guid.NewGuid().ToString("N");
        change.StoreApi(replacement,true);again.Put(change);
        again.Load();check(again.Items[1].ApiValue()==replacement,"replace wrapped value");
        var onDisk=File.ReadAllBytes(path);
        bool refused=false;
        try{again.Put(item);}catch(InvalidDataException){refused=true;}
        check(refused&&onDisk.SequenceEqual(File.ReadAllBytes(path)),"reject stale storage format");
        var reopened=new DesktopPanel(new PortBook(again),prefs.Current,true,false,true,false,()=>{},(o,b)=>{});
        check(reopened.protectApi.IsChecked==true,"ledger determines protection after restart");
        var broken=new Book(path);broken.Load();
        broken.Items[2].Secret=Guid.NewGuid().ToString("D");
        var revert=new DesktopOptions();
        refused=false;
        try{DesktopHost.SavePreferences(prefs,broken,revert);}catch(InvalidOperationException){refused=true;}
        check(refused&&broken.ProtectedApi&&prefs.Current.SessionLock&&onDisk.SequenceEqual(File.ReadAllBytes(path)),"failed conversion restores preferences and retains ledger");
        DesktopHost.SavePreferences(prefs,again,revert);again.Load();
        check(!again.ProtectedApi&&again.Items[1].Secret==replacement&&again.Items[2].Secret==second&&
            Book.Open(File.ReadAllBytes(path)).StartsWith("["),"switch off writes legacy encrypted list");
        var hwnd=new IntPtr(21);
        check(PrivateClipboard.Matches(55,55,hwnd,hwnd)&&!PrivateClipboard.Matches(55,56,hwnd,hwnd)&&
            !PrivateClipboard.Matches(55,55,hwnd,new IntPtr(22))&&!PrivateClipboard.Matches(0,0,hwnd,hwnd),"clear only the same clipboard write");
    }
    internal sealed partial class DesktopHost {
        internal bool CheckLifecycle(string folder,Action<bool,string> check){
            bool locked=parked&&window==null&&icon!=null&&icon.Visible&&app.Windows.Count==0;
            var sample=new Book(Path.Combine(folder,"mock.dat"));sample.Load();
            Func<PortBook> open=()=>{
                var pane=new PortBook(sample){ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,
                    Left=-30000,Top=-30000,ShowActivated=false};
                pane.RememberGuide();
                Attach(pane,false);
                return pane;
            };
            var first=open();
            check(window==first&&app.MainWindow==first,"desktop attaches synthetic view");
            check(!DueToLock(TimeSpan.FromDays(1)),"no default lock");
            store.Store(new DesktopOptions{IdleLock=true,IdleMinutes=3,SessionLock=true});
            StartProtection();
            check(!DueToLock(TimeSpan.FromSeconds(179))&&DueToLock(TimeSpan.FromSeconds(180)),"idle threshold");
            var root=first.Content;
            var draft=first.AccountEditor(null,null);
            draft.WindowStartupLocation=WindowStartupLocation.Manual;
            draft.Left=-30000;draft.Top=-30000;draft.ShowActivated=false;
            var form=draft.Content;
            var field=Tests.Find<TextBox>(draft).First();
            field.Text="unfinished";
            draft.Show();draft.UpdateLayout();
            var combo=Tests.Find<ComboBox>(draft).First();
            combo.IsDropDownOpen=true;draft.UpdateLayout();
            Cover();
            draft.UpdateLayout();
            check(!combo.IsDropDownOpen,"lock dismisses editor popup");
            check(Locked&&first.Content!=root&&draft.Content!=form&&!field.IsVisible,"lock hides main and editor contents");
            int revision=first.sessionRevision;
            FinishResume(false,revision);
            check(Locked&&draft.Content!=form,"cancelled verification keeps editor covered");
            Cover();FinishResume(true,revision);
            check(Locked,"stale approval ignored");
            draft.Close();check(draft.IsVisible&&Locked,"window close cannot discard a locked draft");
            FinishResume(true,first.sessionRevision);
            check(!Locked&&first.Content==root&&draft.Content==form&&field.Text=="unfinished","draft survives lock and resume");
            field.Clear();draft.Close();
            store.Store(new DesktopOptions());StartProtection();
            var edit=new Window{Owner=first,ShowInTaskbar=false,Left=-30000,Top=-30000,ShowActivated=false};
            edit.Show();Exit();
            check(window==first&&!exiting,"tray exit protects an owned editor");
            edit.Close();Park();
            check(first.retired&&first.desktop==null&&window==null&&app.MainWindow==null&&!exiting,"lock releases book window");
            store.Store(new DesktopOptions{KeepInTray=true});
            var second=open();
            second.Close();
            check(window==null&&second.retired&&!exiting&&icon.Visible,"close to tray is opt-in");
            var third=open();Cover();Exit();
            check(exiting&&third.retired&&window==null,"explicit exit overrides tray preference");
            return locked;
        }
    }
    internal static void DesktopTests(string folder,Action<bool,string> check){
        var path=Path.Combine(folder,"desktop.dat");
        var data=new Book(path);data.Load();
        var store=new DesktopStore(path);
        var today=DateTime.Today;
        Func<int,string> day=n=>DesktopOptions.Day(today.AddDays(n));
        check(!store.Current.KeepInTray&&!store.Current.Reminders&&!File.Exists(path+".desktop"),"desktop defaults avoid side effects");
        var now=new Entry{Id="now",Kind="服务器",Host="secret.example.org",Name="不可展示项目",Due=day(0)};
        var near=new Entry{Id="near",Kind="API",Name="接口",Due=day(7)};
        var ssl=new Entry{Id="ssl",Kind="证书",Name="证书",Due=day(1)};
        data.Items.AddRange(new[]{now,near,ssl,
            new Entry{Id="later",Kind="服务器",Name="以后",Due=day(8)},
            new Entry{Id="past",Kind="服务器",Name="过期",Due=day(-1)},
            new Entry{Id="free",Kind="服务器",Name="长期",NoDue=true,Due=day(0)},
            new Entry{Id="bad",Kind="服务器",Name="未填",Due="invalid"},
            new Entry{Id="login",Kind="账号密码",Name="账号",Due=day(0)},
            new Entry{Id="old",Kind="API",Name="归档",Archived=true,Due=day(0)}});
        var host=new PortBook(data);
        int tests=0,changes=0;
        bool auto=false;
        var ui=new DesktopPanel(host,store.Current,true,false,true,false,()=>tests++,(next,boot)=>{
            next.Snapshot(data);store.Store(next);changes++;auto=boot;
        });
        Action<Button> click=button=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(ui.start.IsChecked==false&&!ui.days.IsEnabled&&ui.test.IsEnabled,"off by default");
        click(ui.test);
        check(tests==1&&changes==0&&store.Current.LastSent=="","test notification never commits");
        ui.notify.IsChecked=true;ui.keep.IsChecked=true;ui.start.IsChecked=true;
        ui.time.Text="24:10";click(ui.save);
        check(changes==0&&ui.hint.Text.Contains("09:06"),"invalid time rejected");
        ui.time.Text="09:06";click(ui.save);
        check(changes==1&&auto&&store.Current.Minutes==546&&store.Current.KeepInTray,"simulated settings save");
        var settings=new DesktopPanel(host,store.Current,true,true,true,false,()=>{},(o,b)=>{});
        settings.Dialog.Content=null;
        var frame=new Border{Child=settings.Root,Background=Paint(pale)};
        frame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,host.FontFamily);
        Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop.png"),588,640);
        settings.Tab(false);
        Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop-reminders.png"),588,640);
        Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop-small.png"),430,390);
        check(settings.save.ActualHeight>0&&settings.save.TranslatePoint(new Point(0,settings.save.ActualHeight),frame).Y<=390,"actions stay visible");
        var disabled=new DesktopPanel(host,store.Current,false,false,false,true,()=>{},(o,b)=>{});
        check(!disabled.save.IsEnabled&&!disabled.test.IsEnabled&&!disabled.start.IsEnabled,"missing tray or corrupt preferences");
        var before=today.AddHours(9).AddMinutes(5);
        var at=before.AddMinutes(1);
        check(store.Current.Notice(before)==null,"no early reminder");
        var note=store.Current.Notice(at);
        check(note.Contains("有 2 项")&&note.Contains("今天 1 项")&&!note.Contains(now.Name)&&!note.Contains(now.Host),"reminder scope and privacy");
        string json=Book.Open(File.ReadAllBytes(path+".desktop"));
        check(!json.Contains(now.Host)&&!json.Contains(now.Name)&&json.Contains(day(0)),"date-only cache");
        host.Navigate(0,null,null,Slice.Reminder);
        check(host.list.Children.Count==2&&host.chosen==now.Id,"notice target and ordering");
        data.Changed+=()=>store.UpdateDates(data);
        data.ShowCertificates(true);
        check(store.Current.Notice(at).Contains("有 3 项"),"certificate preference updates snapshot");
        var adjusted=near.Copy();adjusted.Due=day(60);data.Put(adjusted);
        check(store.Current.Notice(at).Contains("有 2 项"),"ledger write updates snapshot");
        bool failed=false;
        try{store.Notify(at,n=>{throw new IOException();});}catch(IOException){failed=true;}
        check(failed&&store.Current.Notice(at)!=null,"failed send does not consume reminder");
        int sent=0;
        check(store.Notify(at.AddHours(4),n=>sent++)&&sent==1,"catch-up after target time");
        var restart=new DesktopStore(path);
        check(!restart.Notify(at.AddHours(5),n=>sent++)&&sent==1,"no repeat after restart");
        check(restart.Notify(at.AddDays(1),n=>sent++)&&sent==2,"new day recalculates");
        check(!restart.Notify(at.AddDays(90),n=>sent++),"no message for empty window");
        var off=restart.Current.Copy();off.Reminders=false;off.Snapshot(data);restart.Store(off);
        check(new DesktopStore(path).Current.Dates.Length==0&&off.Notice(at)==null,"disable clears snapshot");
        check(StartupOption.Command(@"C:\Sample App\Demo.exe")=="\"C:\\Sample App\\Demo.exe\" --tray","quoted startup path");
        var raw=new byte[]{9,8,7};File.WriteAllBytes(path+".desktop",raw);
        var bad=new DesktopStore(path);
        bool refused=false;try{bad.Store(off);}catch(InvalidDataException){refused=true;}
        check(refused&&bad.Unavailable&&File.ReadAllBytes(path+".desktop").SequenceEqual(raw),"corrupt preferences preserved");
    }
    internal static void LiveThemeTests(string folder,Action<bool,string> check){
        var shutdown=Application.Current.ShutdownMode;
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var data=new Book(Path.Combine(folder,"live-theme.dat"));data.Load();
        var e=new Entry{Id="srv",Kind="服务器",Name="开发环境",Host="app.example.org",User="demo",Port="22",NoDue=true};
        data.Items.Add(e);
        var app=new PortBook(data){Left=-27000,Top=-27000,ShowActivated=false,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.Manual};
        try{
            app.RememberGuide();app.Show();app.Navigate(0);app.search.Text="开发";app.UpdateLayout();
            var field=(Border)app.search.Template.FindName("Field",app.search);
            var next=new DesktopPanel(app,new DesktopOptions(),true,false,true,false,()=>{},(o,b)=>{});
            next.Dialog.ShowActivated=false;next.Dialog.Show();next.Dialog.UpdateLayout();
            Action<string> choose=label=>Tests.Find<Button>(next.Root).Single(b=>
                System.Windows.Automation.AutomationProperties.GetName(b)==label||Equals(b.Content,label))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            choose("深色");choose("玫瑰");app.UpdateLayout();next.Dialog.UpdateLayout();
            check(((SolidColorBrush)field.Background).Color==Appearance.Brush("Field").Color&&
                ((SolidColorBrush)app.search.Foreground).Color==Appearance.Brush("Text").Color,"existing search field and text update on live theme change");
            check(app.search.Text=="开发"&&app.chosen==e.Id,"theme preview keeps search and selection");
            app.Navigate(Home);app.UpdateLayout();
            var homeField=(Border)app.homeSearch.Template.FindName("Field",app.homeSearch);
            check(((SolidColorBrush)homeField.Background).Color==Appearance.Brush("Field").Color,"live dark home search field");
            next.Dialog.Close();
            Appearance.Apply(0,0,false);app.UpdateLayout();
            check(((SolidColorBrush)field.Background).Color==Appearance.Brush("Field").Color,"revert visible controls");
        }finally{
            app.Close();Appearance.Apply(0,0,false);Application.Current.ShutdownMode=shutdown;
        }
    }
    internal static void AppearanceTests(string folder,Action<bool,string> check){
        var path=Path.Combine(folder,"appearance.dat");
        var data=new Book(path);data.Load();
        File.WriteAllBytes(path+".desktop",Book.Seal("{\"Days\":14,\"KeepInTray\":true,\"Minutes\":546,\"Dates\":[]}"));
        var store=new DesktopStore(path);
        var original=store.Current;
        check(original.Mode==0&&original.Hue==0&&!original.ReduceMotion&&original.KeepInTray&&original.Days==14,"upgrade previous desktop settings");
        var app=new PortBook(data);
        var panel=new DesktopPanel(app,original,true,false,true,false,()=>{},(o,b)=>store.Store(o));
        var oldCanvas=app.Background;
        Action<string> choose=label=>Tests.Find<Button>(panel.Root).Single(b=>
            System.Windows.Automation.AutomationProperties.GetName(b)==label||Equals(b.Content,label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var originalColor=((SolidColorBrush)oldCanvas).Color;
        panel.Dialog.Content=null;
        var frame=new Border{Child=panel.Root,Background=Paint(pale)};
        frame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Action<string> render=name=>Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),588,640);
        render("appearance");
        check(!original.CompactHome&&!panel.compactHome,"older preferences default to split layout");
        choose("紧凑清单");
        check(panel.compactHome&&!store.Current.CompactHome,"selecting a layout does not write preferences");
        choose("深色");choose("紫罗兰");panel.reduce.IsChecked=true;
        check(Appearance.Dark&&Appearance.Hue==2&&!Appearance.CanAnimate&&
            originalColor!=((SolidColorBrush)oldCanvas).Color,"live preview updates existing controls");
        check(store.Current.Mode==0&&store.Current.Hue==0,"preview does not persist");
        render("appearance-dark");
        Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"appearance-small.png"),420,420);
        choose("启动与提醒");render("reminders-dark");choose("外观");
        choose("保存设置");
        var saved=new DesktopStore(path).Current;
        check(saved.CompactHome,"compact layout persists on restart");
        check(saved.Mode==1&&saved.Hue==2&&saved.ReduceMotion&&saved.KeepInTray&&saved.Days==14&&saved.Minutes==546,"appearance survives restart with prior preferences");
        choose("跟随系统");check(Appearance.Mode==2&&Appearance.Dark==Appearance.SystemDark(),"system appearance");
        choose("恢复默认外观");
        check(!panel.compactHome,"reset restores split layout");
        check(!Appearance.Dark&&Appearance.Hue==0&&!Appearance.Reduced,"defaults");
        Appearance.Apply(saved);
        check(Appearance.Dark&&Appearance.Hue==2,"restore stored theme");
        for(int mode=0;mode<2;mode++){
            for(int hue=0;hue<Appearance.Names.Length;hue++){
                Appearance.Apply(mode,hue,true);
                Func<string,double> luminance=key=>{
                    var c=Appearance.Brush(key).Color;
                    return 0.2126*c.ScR+0.7152*c.ScG+0.0722*c.ScB;
                };
                Func<string,string,double> contrast=(one,two)=>
                    (Math.Max(luminance(one),luminance(two))+.05)/(Math.Min(luminance(one),luminance(two))+.05);
                check(contrast("Fill","White")>=4.5&&contrast("Link","Surface")>=4.5&&contrast("Text","Canvas")>=7&&
                    contrast("Muted","Surface")>=4.5,"theme contrast "+mode+" "+hue);
            }
        }
        Appearance.Apply(1,1,false);
        Action<Window,string,int,int> preview=(dialog,name,w,h)=>{
            var body=(FrameworkElement)dialog.Content;dialog.Content=null;
            var root=new Border{Child=body,Background=dialog.Background};
            root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,dialog.FontFamily);
            Tests.Render(root,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),w,h);
        };
        preview(app.AccountEditor(null,"测试应用"),"account-dark",520,700);
        preview(app.AssetEditor(null,false),"editor-dark",580,690);
        TextBlock hint;StackPanel buttons;
        var gate=UnlockView(out hint,out buttons);
        Add(buttons,B("使用 Windows Hello",()=>{},accent,navy));Add(buttons,B("退出",()=>{},"#244457","White"));
        preview(gate,"unlock-dark",425,298);
        check(!File.Exists(path),"visual preference changes never create a ledger");
        Appearance.Apply(99,-1,false);
        check(Appearance.Mode==0&&Appearance.Hue==0,"unknown theme fallback");
    }
    internal static void OrganizationTests(string folder,Action<bool,string> check){
        var book=new Book(Path.Combine(folder,"organization.dat"));book.Load();
        var a=new Entry{Id="srv",Kind="服务器",Name="博客主站",Host="demo.example.org",User="demo",Port="22",Due="2031-05-05",Role="内容服务"};
        var b=new Entry{Id="acc",Kind="账号密码",Name="Alpha",Host="https://example.org/",NoDue=true,SourceId=a.Id};
        var c=new Entry{Id="api",Kind="API",Name="Beta",Due="2030-02-06"};
        var d=new Entry{Id="cert",Kind="证书",Name="站点证书",Due="2030-02-07"};
        var archived=new Entry{Id="old",Kind="API",Name="隐藏项目",Archived=true};
        foreach(var e in new[]{a,b,c,d,archived})book.Put(e);
        var ledger=File.ReadAllBytes(book.PathName);
        string file=book.PathName+".organization";
        var app=new PortBook(book);app.Navigate(0);
        var org=app.organization;
        Func<string[]> ids=()=>app.list.Children.OfType<Button>().Select(x=>(string)x.Tag).ToArray();
        check(!File.Exists(file)&&ids().SequenceEqual(new[]{"srv","acc","api"}),"legacy book opens without writes");
        var editor=app.OrganizationDialog(a);
        var inputs=Tests.Find<TextBox>(editor).ToArray();
        inputs[0].Text="  个人项目  ";inputs[1].Text="博客， 生产环境; Web,web、博客";
        Action<DependencyObject,string> click=(root,label)=>Tests.Find<Button>(root).Single(x=>Equals(x.Content,label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        click(editor,"保存设置");
        check(org.Get(a).Group=="个人项目"&&org.Get(a).Tags.SequenceEqual(new[]{"博客","生产环境","Web"}),"editor trims, splits and deduplicates");
        org.Assign(b,"个人项目","博客，控制台");
        org.Assign(c,"开发环境","测试，开发");
        org.Assign(d,"隐藏证书组","证书标签");
        org.Assign(archived,"存档分组","隐藏标签");
        var cancel=app.OrganizationDialog(a);
        Tests.Find<TextBox>(cancel).First().Text="未保存";click(cancel,"取消");
        check(org.Get(a).Group=="个人项目","cancel leaves previous labels intact");
        bool rejected=false;
        try{org.Assign(a,"错误","1,2,3,4,5,6,7,8,9");}catch(ArgumentException){rejected=true;}
        check(rejected&&org.Get(a).Group=="个人项目","too many tags rejected");
        rejected=false;
        try{org.Assign(a,"未分组","");}catch(ArgumentException){rejected=true;}
        check(rejected&&org.Get(a).Group=="个人项目","reserved filter names cannot shadow real groups");
        check(app.BuildQuickMenu().Items.OfType<MenuItem>().Any(i=>Equals(i.Header,"设置分组与标签")),"shortcut menu links to labels");
        var preview=app.OrganizationDialog(a);
        Action<Window,string> render=(dialog,name)=>{
            var frame=new Border{Child=null,Background=dialog.Background};
            var body=(FrameworkElement)dialog.Content;dialog.Content=null;frame.Child=body;
            frame.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,dialog.FontFamily);
            Tests.Render(frame,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),550,520);
        };
        render(preview,"organize");
        app.Navigate(0);
        var picker=app.FilterDialog(book.VisibleItems.Where(e=>!e.Archived).ToList());
        check(!Tests.Find<Button>(picker).Any(x=>Equals(x.Content,"证书标签")||Equals(x.Content,"隐藏标签")),"picker respects visibility");
        click(picker,"个人项目");click(picker,"博客");click(picker,"生产环境");
        check(Tests.Find<TextBlock>(picker).Any(t=>t.Text.Contains("共 1 条")),"combined filter live count");
        click(picker,"应用筛选");
        check(ids().SequenceEqual(new[]{"srv"})&&app.tagFilter.Length==2,"all labels required");
        var selected=app.FilterDialog(book.VisibleItems.Where(e=>!e.Archived).ToList());
        render(selected,"label-filter");
        app.OpenRelated(a,Accounts);
        check(!app.HasLabels&&app.chosen==b.Id,"related directory resets label criteria");
        app.returnToServer();
        check(app.groupFilter=="个人项目"&&app.tagFilter.Length==2&&app.chosen==a.Id,"related back restores labels");
        click(app.summary,"移除");
        app.search.Text="个人项目 web";check(ids().Single()==a.Id,"group and case insensitive tag search");
        app.search.Clear();app.ApplyLabels("个人项目",new[]{"博客"});
        app.ChangeOrder(AssetOrder.ReverseDue);
        var grid=(Grid)app.Content;app.Content=null;grid.Background=app.Background;
        grid.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"organized.png"),1140,785);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"organized-small.png"),940,575);
        check(app.cards.ViewportHeight>0&&app.scroll.ViewportHeight>0,"compact catalog and details scroll");
        check(ids().SequenceEqual(new[]{"srv","acc"}),"group with tag and ordering");
        app.Navigate(0);check(ids().SequenceEqual(new[]{"srv","api","acc"}),"descending date unknown last");
        var menu=app.SortMenu(new Button());
        check(menu.Items.OfType<MenuItem>().Single(i=>i.IsChecked).Header.ToString()=="到期从远到近","sort menu indicates selection");
        menu.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,"到期从近到远")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        check(ids().SequenceEqual(new[]{"api","srv","acc"}),"ascending date unknown last");
        app.ChangeOrder(AssetOrder.Name);check(Array.IndexOf(ids(),"acc")<Array.IndexOf(ids(),"api"),"name ascending");
        app.ChangeOrder(AssetOrder.ReverseName);check(Array.IndexOf(ids(),"acc")>Array.IndexOf(ids(),"api"),"name descending");
        app.StarEntry(c);app.ChangeOrder(AssetOrder.Stars);check(ids().First()==c.Id,"starred first");
        app.ChangeOrder(AssetOrder.Group);
        check(Math.Abs(Array.IndexOf(ids(),"srv")-Array.IndexOf(ids(),"acc"))==1,"groups contiguous");
        var restart=new PortBook(book);
        check(!restart.organization.Unavailable&&restart.organization.Order(0)==AssetOrder.Group&&
            restart.organization.Order(1)==AssetOrder.Default&&restart.organization.Get(b).Tags.Contains("控制台"),"settings survive restart per directory");
        check(Tests.Find<TextBlock>(restart.view).Any(t=>t.Text=="资产分组")&&!Tests.Find<TextBlock>(restart.view).Any(t=>t.Text=="存档分组"),"overview groups respect visibility");
        restart.organization.Assign(c,"","");
        restart.Navigate(0);restart.ApplyLabels("",new string[0]);
        check(restart.chosen==c.Id&&restart.list.Children.Count==1,"ungrouped after clearing");
        check(ledger.SequenceEqual(File.ReadAllBytes(book.PathName)),"labels never rewrite book");
        var bytes=File.ReadAllBytes(file);
        check(!Encoding.UTF8.GetString(bytes).Contains("个人项目")&&!Book.Open(bytes).Contains(a.Host),"encrypted settings contain no host");
        File.WriteAllBytes(file,new byte[]{1,2,3});
        var bad=new LocalOrganization(book.PathName);
        bool protectedFile=false;
        try{bad.Assign(b,"test","");}catch(InvalidDataException){protectedFile=true;}
        check(bad.Unavailable&&protectedFile&&File.ReadAllBytes(file).Length==3,"unreadable sidecar retained");
    }
    internal static void ShortcutTests(string folder,Action<bool,string> check){
        var book=new Book(Path.Combine(folder,"shortcuts.dat"));book.Load();
        var server=new Entry{Id="example-server",Kind="服务器",Name="研发环境",Host="example.org",User="demo",Port="22",NoDue=true,DockerEnabled=true};
        var account=new Entry{Id="example-account",Kind="账号密码",Name="应用控制台",NoDue=true,Host="https://example.org/"};
        var cert=new Entry{Id="example-cert",Kind="证书",Name="站点证书",Host="example.org"};
        var api=new Entry{Id="example-api",Kind="API",Name="接口",NoDue=true};
        foreach(var e in new[]{server,account,cert,api})book.Put(e);
        book.ShowCertificates(true);
        var ledger=File.ReadAllBytes(book.PathName);
        var app=new PortBook(book);
        app.Navigate(0);app.search.Text="研发";app.Refresh();app.search.Clear();app.SelectResult(1);
        check(!app.shortcuts.HasHistory,"implicit catalog selections never recorded");
        Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        click(app.list.Children.OfType<Button>().Single(b=>Equals(b.Tag,server.Id)));
        check(app.shortcuts.Resolve(book,false).Single()==server,"catalog click records asset");
        click(Tests.Find<Button>(app.view).Single(b=>Equals(b.ToolTip,"加入收藏   Ctrl + D")));
        check(app.shortcuts.Starred(server.Id),"star button");
        var tools=app.BuildQuickMenu().Items.OfType<MenuItem>().Select(m=>(string)m.Header).ToList();
        check(tools.Contains("取消收藏")&&tools.Contains("同步 Docker")&&tools.Contains("添加账号"),"contextual actions");
        app.OpenEntry(account);app.OpenEntry(cert);app.OpenEntry(account);
        check(app.shortcuts.Resolve(book,false).SequenceEqual(new[]{account,cert,server}),"most recent first without duplicate");
        app.StarEntry(account);app.StarEntry(cert);
        var restart=new PortBook(book);
        check(restart.shortcuts.Resolve(book,true).SequenceEqual(new[]{cert,account,server})&&
            restart.shortcuts.Resolve(book,false).First()==account,"local preferences survive restart");
        restart.Navigate(Favorites);
        check(restart.list.Children.Count==3&&restart.chosen==cert.Id,"favorites directory");
        restart.search.Text="应用";
        check(restart.chosen==account.Id&&restart.list.Children.Count==1,"favorites search");
        restart.StarEntry(account);
        check(restart.chosen==null&&restart.shortcuts.Resolve(book,false).Contains(account),"unstar preserves history");
        book.ShowCertificates(false);server.Archived=true;restart.Navigate(Home);
        check(!restart.shortcuts.Resolve(book,true).Any()&&restart.shortcuts.Resolve(book,false).Single()==account,"hidden and archived excluded");
        restart.OpenEntry(server);restart.OpenEntry(cert);
        check(restart.filter==Home,"stale shortcut cannot open hidden asset");
        server.Archived=false;book.ShowCertificates(true);server.Name="已重命名";
        check(restart.shortcuts.Resolve(book,true).Last().Name==server.Name,"rename follows ID");
        restart.Navigate(Recent);
        check(restart.chosen==account.Id&&restart.list.Children.Count==3,"recent directory after visibility restored");
        check(Equals(restart.QuickAction(account).ToolTip,"打开网站")&&Equals(restart.QuickAction(cert).ToolTip,"检查网站 HTTPS"),"quick targets");
        var invalid=account.Copy();invalid.Host="file:///example";
        check(Equals(restart.QuickAction(invalid).ToolTip,"查看详情")&&Equals(restart.QuickAction(api).ToolTip,"查看详情"),"no unsafe URL or credential copy");
        var held=server.Copy();held.Hold=true;held.Key="unused";held.Hosts="unused";
        check(Equals(restart.QuickAction(held).ToolTip,"查看详情"),"no SSH shortcut on hold");
        click(restart.QuickAction(api));
        check(restart.filter==3&&restart.chosen==api.Id&&restart.shortcuts.Resolve(book,false).First()==api,"safe action opens right record");
        restart.Navigate(Home);
        var routed=book.Items.Single(e=>e.Id==server.Id);
        routed.TailName="lab";routed.Key="fixture";routed.Hosts="fixture";
        bool selectedBeforeConnect=false;
        click(restart.QuickAction(routed,false,e=>selectedBeforeConnect=restart.chosen==e.Id&&restart.filter==1));
        check(selectedBeforeConnect,"automatic SSH needs the right selection before route detection");
        for(int i=0;i<14;i++){
            var item=new Entry{Id="new-"+i,Name="sample",Kind="API"};book.Items.Add(item);restart.Visit(item);
        }
        var history=restart.shortcuts.Resolve(book,false);
        check(history.Count==12&&history.First().Id=="new-13"&&history.Last().Id=="new-2","bounded history");
        check(restart.shortcuts.Clear()&&!new LocalShortcuts(book.PathName).HasHistory&&restart.shortcuts.Starred(server.Id),"clear history only");
        check(ledger.SequenceEqual(File.ReadAllBytes(book.PathName)),"shortcuts never write ledger");
        var file=book.PathName+".shortcuts";
        var bytes=File.ReadAllBytes(file);
        check(!Encoding.UTF8.GetString(bytes).Contains(server.Id)&&!Book.Open(bytes).Contains(server.Host),"preferences store only protected IDs");
        File.WriteAllBytes(file,new byte[]{1,2,3});
        var broken=new PortBook(book);
        check(broken.shortcuts.Unavailable&&!broken.shortcuts.Toggle(server.Id)&&File.ReadAllBytes(file).Length==3,"bad preferences retained");
    }
    internal static void OverviewTests(string folder,Action<bool,string> check){
        var book=new Book(Path.Combine(folder,"overview.dat"));book.Load();
        Func<int,string> day=n=>DateTime.Today.AddDays(n).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        Func<string,int,string,string,Entry> server=(name,delta,price,period)=>new Entry{
            Name=name,Id=Guid.NewGuid().ToString("N"),Kind="服务器",Price=price,Cycle=period,
            Host="demo.example.net",Port="22",User="demo",Due=day(delta),Role="网站服务",Provider="示例云"};
        var front=server("博客主站",0,"CNY 1,200.00","年付");
        var storage=server("图片存储",7,"USD 15","季付");
        var backup=server("备份节点",30,"48 元","半年付");
        var expired=server("开发环境",-1,"999 元","每月");
        var standby=server("临时节点",45,"80 元","月付");standby.Auto="不续费";
        var unknown=server("测试节点",60,"$9","月付");unknown.Due="";
        var archived=server("隐藏记录",1,"123 元","月付");archived.Archived=true;
        var api=new Entry{Id="api",Name="翻译接口",Kind="API",Due=day(12),Provider="示例平台",Price="USD 200",Cycle="月付"};
        var cert=new Entry{Id="cert",Name="网站证书",Kind="证书",Due=day(23),Provider="CertD",Host="demo.example.org"};
        var account=new Entry{Id="acc",Name="控制台",Kind="账号密码",Due=day(3),NoDue=true,User="sample",Notes="private-note"};
        book.Items.AddRange(new[]{storage,front,backup,expired,standby,unknown,api,cert,account,archived});
        check(ServerFee.For(front).Monthly==100m&&ServerFee.For(backup).Annual==96m,"yearly and semiannual costs");
        check(ServerFee.For(storage).Monthly==5m&&ServerFee.Parse("HK$ 20","2 年").Annual==10m,"quarter and two year charges");
        check(ServerFee.For(expired).Reason!=null&&ServerFee.For(standby).Reason!=null&&ServerFee.For(archived).Reason!=null,"fee exclusions");
        check(ServerFee.For(unknown).Reason!=null&&ServerFee.Parse("¥20","月付").Reason!=null&&ServerFee.Parse("12","月付").Reason!=null,"ambiguous currency");
        check(ServerFee.Parse("USD 1,00","每月").Reason!=null&&ServerFee.Parse("CNY 10元","每年").Reason!=null&&ServerFee.Parse("10元","按量").Reason!=null,"invalid payment fields");
        check(ServerFee.Display(ServerFee.Parse("1 元","季付").Monthly)=="0.33"&&ServerFee.Parse("1 元","季付").Annual==4m,"round only when displayed");
        check(TimelineItems(book.VisibleItems,30).SequenceEqual(new[]{front,storage,api,backup}),"sorted timeline boundaries");
        book.ShowCertificates(true);
        check(TimelineItems(book.VisibleItems,90).Count==6&&TimelineItems(book.Items,0).Count==6,"unlimited timeline and archive exclusion");
        var app=new PortBook(book);
        Func<string,bool> has=label=>Tests.Find<TextBlock>(app.view).Any(x=>x.Text==label);
        Action<string> click=label=>Tests.Find<Button>(app.view).Single(x=>Equals(x.Content,label)||
            (x.Content is DependencyObject&&Tests.Find<TextBlock>((DependencyObject)x.Content).Any(y=>y.Text==label)))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(app.filter==Home&&app.left.Visibility==Visibility.Collapsed&&!has("隐藏记录")&&!has("private-note"),"homepage default and privacy");
        check(has("常用入口")&&has("近期到期"),"homepage should pair shortcuts with due items");
        check(app.HomeDates(book.VisibleItems).SequenceEqual(new[]{expired,front,storage,api,cert,backup}),"default includes overdue and day 30");
        click("7 天");
        check(app.HomeDates(book.VisibleItems).SequenceEqual(new[]{front,storage}),"seven day filter includes today through day seven only");
        click("30 天");
        check(app.HomeDates(book.VisibleItems).Count==5,"month filter excludes expired");
        click("含逾期");
        check(has("108.00")&&has("5.00")&&has("CNY")&&has("USD"),"currency groups and totals");
        var grid=(Grid)app.Content;app.Content=null;grid.Background=app.Background;
        grid.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,app.FontFamily);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"overview.png"),1170,780);
        account.Host="https://example.org/";
        app.StarEntry(cert);app.StarEntry(account);app.StarEntry(front);
        front.Portal="https://example.net/";
        app.Visit(storage);app.Visit(account);app.Refresh();
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"favorites.png"),1200,830);
        app.organization.Assign(front,"个人项目","生产环境，博客");
        app.organization.Assign(account,"个人项目","控制台");
        app.organization.Assign(storage,"个人项目","图片");
        app.organization.Assign(expired,"开发环境","测试");
        app.organization.Assign(standby,"开发环境","测试");
        app.Refresh();
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"groups.png"),1200,840);
        var edit=app.AssetEditor(front,true);
        Tests.Find<TextBox>(edit).Single(x=>x.Text==front.Due).Text=day(365);
        Tests.Find<Button>(edit).Single(x=>Equals(x.Content,"保存记录")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(app.filter==Home&&!app.HomeDates(book.VisibleItems).Any(x=>x.Id==front.Id)&&
            app.status.Text.Contains("剩余 365 天"),"home renewal updates date without navigation");
        click("撤销登记");
        check(book.Items.Single(x=>x.Id==front.Id).Days==0,"undo renewal restores original date");
        front=book.Items.Single(x=>x.Id==front.Id);
        app.status.Text="本机账簿    ·    Ctrl + F 搜索    ·    Ctrl + N 新增";
        app.SetCompactHome(true);
        check(app.compactHome&&has("近期到期")&&app.HomeDates(book.VisibleItems).Count==6,"compact uses the same deadlines");
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"compact.png"),1200,810);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"compact-small.png"),940,620);
        app.SetCompactHome(false);
        Appearance.Apply(1,2,false);
        var darkHome=new PortBook(book);
        var darkGrid=(Grid)darkHome.Content;darkHome.Content=null;darkGrid.Background=darkHome.Background;
        darkGrid.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,darkHome.FontFamily);
        Tests.Render(darkGrid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"overview-dark.png"),1200,840);
        Appearance.Apply(0,1,false);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"overview-jade.png"),1200,840);
        Appearance.Apply(0,0,false);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"groups-small.png"),940,605);
        click("最近访问");
        check(app.recentTab&&Tests.Find<Button>(app.view).Any(x=>Equals(x.ToolTip,"查看详情 · 图片存储")),"shelf toggle");
        app.Navigate(Favorites);
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"star-detail.png"),1050,725);
        Appearance.Apply(1,3,false);
        var themed=new PortBook(book);themed.Navigate(Favorites);
        var detailRoot=(Grid)themed.Content;themed.Content=null;detailRoot.Background=themed.Background;
        detailRoot.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,themed.FontFamily);
        Tests.Render(detailRoot,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"detail-dark.png"),1050,725);
        Appearance.Apply(0,0,false);
        app.Navigate(Home);
        click("年化");
        check(has("1,296.00")&&has("60.00"),"annual switch");
        click("查看明细及未计入原因");
        check(has("已标记不续费")&&has("请明确金额和币种，如 120 元或 USD 15"),"fee details");
        click("90 天");click("下一页");
        check(app.offset==4&&has("临时节点"),"timeline pagination");
        click("上一页");
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"overview-narrow.png"),940,620);
        click("网站证书");
        check(app.chosen==cert.Id&&app.filter==2&&app.left.Visibility==Visibility.Visible,"open dated certificate");
        app.Navigate(Home);app.showFees=false;app.Refresh();
        click("已过期");
        check(app.filter==4&&app.slice==Slice.Expired&&app.chosen==expired.Id,"open expired list");
        app.Navigate(Home);
        Tests.Find<Button>(app.view).First(x=>Equals(x.ToolTip,"查看30 天内到期")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(app.filter==0&&app.slice==Slice.Soon&&app.list.Children.Count==5,"overview count matches catalog");
        front.Hold=true;
        cert.SourceId=front.Id;cert.CertDomain="*.example.org";cert.Certd=new CertdReport{state="active",task="error",expires=day(23)+" 12:00:00"};
        app.Navigate(Home);click("主机待核验");
        check(app.chosen==front.Id&&app.list.Children.Count==1,"host review scope");
        app.Navigate(Home);click("CertD 异常");
        check(app.chosen==cert.Id&&app.list.Children.Count==1,"certificate warning scope");
        app.Navigate(4);
        check(app.list.Children.Count==7,"multiple issues on a single asset count once");
        var sameDay=front.Copy();sameDay.Id="same";sameDay.Name="当天另一项";
        check(TimelineItems(new[]{front,sameDay,storage},30).Take(2).All(x=>x.Days==0),"same-day deadlines");
        app.Navigate(Home);app.FindRecords();
        check(app.filter==Home&&app.left.Visibility==Visibility.Collapsed,"search stays on homepage");
        app.homeSearch.Text="博客 生产环境";
        check(app.homeMatches.SequenceEqual(new[]{front}),"home combines name and tag");
        app.homeSearch.Text="private-note";
        check(app.homeMatches.Count==0,"notes excluded from home search");
        app.homeSearch.Text="隐藏记录";
        check(app.homeMatches.Count==0,"archives excluded from home search");
        app.homeSearch.Text="开发环境";
        var historyBefore=app.shortcuts.Resolve(book,false).ToArray();
        app.MoveHomeSelection(1);
        check(app.homeIndex==1&&app.shortcuts.Resolve(book,false).SequenceEqual(historyBefore),"search preview does not write history");
        app.MoveHomeSelection(1);
        check(app.homeIndex==1,"end of search results");
        Tests.Render(grid,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"home-search.png"),940,620);
        app.Navigate(1);
        check(app.homeSearch.Text==""&&app.homeMatches.Count==0,"leave search without hidden matches");
        app.Navigate(Home);
        check(app.homeSearch.Text==""&&has("常用入口"),"home restores layout");
        var newFront=front.Copy();newFront.Due=day(60);
        app.RegisterRenewal(front,newFront);
        var edited=newFront.Copy();edited.Due=day(80);
        book.Put(edited);app.UndoRenewal();
        check(book.Items.Contains(edited),"do not undo over a later edit");
        app.Navigate(1);app.Navigate(Home);
        check(app.renewed==null,"navigation expires undo");
        app.homeSearch.Text="网站证书";
        book.ShowCertificates(false);app.Refresh();
        check(!app.homeMatches.Contains(cert),"hide certificate while searching");
        app.homeSearch.Clear();
        var beforeNavigation=File.ReadAllBytes(book.PathName);
        book.Items.Clear();book.Items.Add(cert);book.ShowCertificates(false);app.Navigate(Home);
        check(!has("网站证书")&&has("当前没有可显示的资产"),"hidden only");
        book.Items.Add(archived);app.Refresh();click("查看已归档记录");
        check(app.chosen==archived.Id&&File.ReadAllBytes(book.PathName).SequenceEqual(beforeNavigation),"archived only, no data changes");
    }
}
