using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;

public partial class Book {
    public void AddServers(List<Entry> entries){
        if(entries.Any(e=>!e.Server||Items.Any(x=>x.Id==e.Id)))throw new InvalidOperationException("已有同名服务器记录，未覆盖。");
        Commit(Items.Concat(entries).ToList());
    }
}

public partial class PortBook {
    void PairDevices(Entry only=null,bool received=false){
        if(syncing||connecting){status.Text="请等待连接完成。";return;}
        HidePassword();
        var window=new Window{Owner=this,Title="让新电脑连接服务器 · PortBook",
            Width=Math.Min(680,SystemParameters.WorkArea.Width),MinWidth=Math.Min(470,SystemParameters.WorkArea.Width),
            Height=Math.Min(735,SystemParameters.WorkArea.Height),Background=Paint(pale),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,UseLayoutRounding=true};
        var panel=new AccessPanel(this,window,only,received);
        window.Content=panel.Root;
        window.ShowDialog();
    }

    internal sealed class AccessPanel {
        internal readonly Grid Root=new Grid{Background=Paint(pale)};
        readonly PortBook app;
        readonly Window window;
        readonly Entry only;
        readonly StackPanel body=new StackPanel{Margin=new Thickness(24,21,24,22)};
        readonly ScrollViewer scroller;
        readonly Dictionary<CheckBox,Entry> targets=new Dictionary<CheckBox,Entry>();
        bool busy;
        DeviceRequest request;
        string savedRequest,requestPrint,receiptPath,receiptCode,report;
        int issued;
        enum Stage { Request, Approve, Import }
        internal AccessPanel(PortBook app,Window window,Entry only=null,bool received=false){
            this.app=app;this.window=window;this.only=only;
            scroller=Scroll(body);Root.Children.Add(scroller);
            window.Closing+=(s,a)=>{if(busy)a.Cancel=true;};
            bool trusted=only!=null||app.book.Items.Any(x=>x.Server&&!x.Archived&&!x.Hold&&!String.IsNullOrEmpty(x.HostPrint)&&!String.IsNullOrEmpty(x.Fingerprint));
            ShowStage(received?Stage.Import:trusted?Stage.Approve:Stage.Request);
        }
        Button Choice(string title,bool current,Stage stage){
            var button=B(title,()=>{if(!current)ShowStage(stage);},current?navy:"#DFE8EC",current?"White":ink);
            button.Padding=Space(8,11,8,11);
            button.FontWeight=FontWeights.SemiBold;
            return button;
        }
        void ShowStage(Stage stage){
            body.Children.Clear();targets.Clear();scroller.ScrollToTop();
            Add(body,T("让新电脑连接服务器",23,ink,true));
            Add(body,T("配对后，你和新电脑上的 AI 助手都可以用 SSH 登录获准的服务器。",13,muted),6);
            bool approving=stage==Stage.Approve;
            if(only==null){
                var roles=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
                Add(roles,Choice("这是新电脑，我要申请访问",!approving,savedRequest==null?Stage.Request:Stage.Import));
                Add(roles,Choice("这是原电脑，我来批准访问",approving,Stage.Approve));
                Add(body,roles,18);
            }
            var steps=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
            int i=0;
            var currentStep=stage==Stage.Import&&savedRequest!=null?Stage.Approve:stage;
            if(approving&&issued>0&&report!=null)currentStep=Stage.Import;
            foreach(string label in new[]{"新电脑发申请","原电脑批准","新电脑导入"}){
                bool here=i==(int)currentStep;
                var text=T((++i)+"  "+label,13,here?green:muted,here);
                text.TextAlignment=TextAlignment.Center;
                var cell=Box(text,here?"#D6EFE7":"Transparent",9,8);
                Add(steps,cell);
            }
            Add(body,steps,12);
            if(approving)ApprovePage();
            else if(stage==Stage.Request)RequestPage();
            else ImportPage();
            Add(body,T("只在自己的可信电脑间传递文件。原电脑的私钥、网站密码和 API 密钥不会随文件转移。",12,muted),15);
        }
        StackPanel Card(string title,string help){
            var card=new StackPanel();
            Add(card,T(title,17,ink,true));
            Add(card,T(help,13,muted),8);
            Add(body,Box(card),12);
            return card;
        }
        Button Primary(Panel card,string label,Action action){
            var button=B(label,action,green,"White");button.Padding=Space(12,11,12,11);
            Add(card,button,15);return button;
        }
        static void Code(Panel card,string title,string value){
            Add(card,T(title,12,green,true),12);
            var code=T(value,14,ink,true);
            code.FontFamily=new System.Windows.Media.FontFamily("Consolas");
            Add(card,Box(code,pale,10,6),5);
        }
        void RequestPage(){
            var card=Card("先在这台电脑上生成申请文件",
                "两台电脑都要打开 PortBook。保存申请文件（.pbreq）后，用 U 盘或可信的方式把它交给已经能登录服务器的原电脑。");
            Primary(card,"保存本机的申请文件",SaveRequest);
            Add(card,T("本机会生成或复用自己的 SSH 密钥。申请文件只包含设备名、公钥和格式版本。",12,muted),10);
            var next=Card("已经拿到原电脑发回的文件？","如果收到的是授权文件（.pbgrant），可以直接完成最后一步。");
            Add(next,B("我有授权文件，去导入",()=>ShowStage(Stage.Import)),12);
        }
        void SaveRequest(){
            var pick=new SaveFileDialog{Filter="访问申请文件|*.pbreq",FileName="PortBook-"+Environment.MachineName+".pbreq",DefaultExt=".pbreq"};
            if(pick.ShowDialog(window)!=true)return;
            if(File.Exists(pick.FileName))throw new IOException("请使用新的文件名。");
            if(MessageBox.Show(window,"为便于 AI 和 OpenSSH 连接，本机生成的独立密钥不设口令。同一 Windows 用户下的程序可以直接使用它。请只在可信的个人电脑上继续。","确认生成设备申请",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            if(app.Locked)return;
            var req=Pairing.Request(Pairing.LocalKey,true);
            Pairing.Write(pick.FileName,req);
            savedRequest=pick.FileName;requestPrint=req.Verify();
            ShowStage(Stage.Import);
        }
        void ImportPage(){
            if(savedRequest!=null){
                var sent=Card("申请已保存，接下来换到原电脑",
                    "把下面的文件带到原电脑。打开「让新电脑连服务器」，选择「这是原电脑，我来批准访问」，打开申请并逐字核对指纹。");
                Add(sent,T(savedRequest,13,ink,true),8);
                Code(sent,"新电脑公钥指纹 · 请保留此页面供原电脑核对",requestPrint);
            }
            var card=Card("在这台新电脑上导入授权文件",
                "拿到原电脑生成的 .pbgrant 文件后，用发起申请时的 Windows 账户打开它。核对两台电脑显示的核对码，再导入服务器。");
            Primary(card,"选择授权文件并核对",Import);
            Add(card,B("返回第一步，生成申请文件",()=>ShowStage(Stage.Request)),9);
        }
        void Import(){
            var open=new OpenFileDialog{Filter="授权文件|*.pbgrant"};
            if(open.ShowDialog(window)!=true||app.Locked)return;
            string digest=Pairing.Digest(open.FileName);
            var receipt=Pairing.Read<Receipt>(open.FileName);
            if(digest!=Pairing.Digest(open.FileName))throw new InvalidDataException("文件发生变化，请重新选择。");
            var records=Pairing.Prepare(receipt,Pairing.LocalKey);
            var fresh=records.Where(e=>!app.book.Items.Any(x=>x.Id==e.Id)).ToList();
            if(fresh.Count==0){MessageBox.Show(window,"这些服务器已经在本机账簿中，已有记录保持不变。","无需重复导入");return;}
            if(MessageBox.Show(window,"请与原电脑核对授权文件的核对码\n"+digest+"\n\n"+String.Join("\n",fresh.Select(x=>x.User+"@"+Book.Address(x)))+
                "\n\n仅在核对码相同时导入，已有记录保持不变。","导入服务器",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            if(app.Locked)return;
            foreach(var item in fresh)Pairing.SaveHosts(item,receipt.Grants.Single(g=>g.Id==item.Id));
            app.book.AddServers(fresh);
            app.Navigate(1,fresh[0].Id);
            app.status.Text="已导入 "+fresh.Count+" 台服务器。点「打开 SSH」登录，或「复制 SSH 命令」交给本机 AI 助手。";
            window.Close();
        }
        void ApprovePage(){
            if(report!=null){
                var result=Card(issued>0?"把授权文件带回新电脑":"尚未确认任何服务器",report);
                if(issued>0){
                    Add(result,T(receiptPath,13,ink,true),9);
                    Code(result,"授权文件核对码 · 在新电脑上核对",receiptCode);
                    Add(result,T("在新电脑的「让新电脑连服务器」中选择导入授权文件。请保留此页面，直到两边的核对码一致。",13,muted),12);
                }
                Add(result,B("处理另一份申请或重试",()=>{report=null;request=null;ShowStage(Stage.Approve);}),15);
                return;
            }
            if(request==null){
                var intro=Card("先打开新电脑发来的申请文件",
                    "如果还没有 .pbreq 文件，请先在新电脑上打开「让新电脑连服务器」，选择「这是新电脑，我要申请访问」并保存申请文件。");
                if(only!=null)Add(intro,T("本次仅可授权给 "+only.Name+" · "+only.User+"@"+Book.Address(only),13,green,true),12);
                Primary(intro,"打开新电脑的申请文件",OpenRequest);
                Add(intro,T("打开文件只会显示申请信息。勾选服务器、确认指纹并通过 Windows Hello 后才会授权。",12,muted),9);
            }else{
                var identity=new StackPanel();
                Add(identity,Pair(T("申请设备   "+request.Device,16,ink,true),B("更换申请文件",OpenRequest)));
                Code(identity,"请与新电脑逐字核对公钥指纹",request.Verify());
                Add(body,Box(identity),12);
            }
            var servers=app.book.Items.Where(e=>e.Server&&!e.Archived&&(only==null||e==only)).ToList();
            var area=Card(request==null?"本机的服务器": "允许新电脑登录哪些账号？",
                servers.Count==0?"本机还没有服务器。请在已经配置 SSH 的原电脑上批准，或先添加服务器。":
                request==null?"打开申请后可勾选要授权的账号。":"仅勾选你愿意让新电脑持续访问的账号。授权后如需撤销，请在服务器上移除对应公钥。");
            foreach(var server in servers){
                string reason=null;
                if(server.Hold)reason="已暂停，请先在服务器详情核验身份。";
                else try{Book.Arguments(server);}
                catch(Exception ex){reason=ex.GetType()==typeof(Exception)?ex.Message:"无法核对本机 SSH 文件，请检查服务器设置。";}
                var name=new StackPanel();
                Add(name,T(server.Name+"   ·   "+server.User+"@"+Book.Address(server),14,ink,true));
                if(reason!=null)Add(name,T(reason,12,amber),4);
                else if(server.User=="root")Add(name,T("完整管理员权限",12,amber,true),4);
                if(reason==null&&request!=null){
                    var checkbox=new CheckBox{Content=name,HorizontalContentAlignment=HorizontalAlignment.Stretch,IsChecked=false,Padding=Space(8,0)};
                    targets.Add(checkbox,server);
                    Add(area,checkbox,14);
                }else Add(area,name,14);
            }
            if(request==null||targets.Count==0)return;
            var submit=Primary(area,"请先勾选服务器",Approve);
            submit.IsEnabled=false;
            RoutedEventHandler update=(s,a)=>{
                int count=targets.Keys.Count(x=>x.IsChecked==true);
                submit.IsEnabled=count>0;
                submit.Content=count==0?"请先勾选服务器":"核对并授权 "+count+" 台服务器，保存授权文件";
            };
            foreach(var box in targets.Keys){box.Checked+=update;box.Unchecked+=update;}
        }
        void OpenRequest(){
            var open=new OpenFileDialog{Filter="访问申请文件|*.pbreq"};
            if(open.ShowDialog(window)!=true)return;
            ReviewRequest(Pairing.Read<DeviceRequest>(open.FileName));
        }
        internal void ReviewRequest(DeviceRequest next){
            next.Verify();
            request=next;
            ShowStage(Stage.Approve);
        }
        async void Approve(){
            if(busy||request==null)return;
            var selected=targets.Where(p=>p.Key.IsChecked==true).Select(p=>p.Value).ToArray();
            if(selected.Length==0)return;
            busy=true;body.IsEnabled=false;
            try{
                var req=request;
                string fp=req.Verify();
                var response=new Receipt{Fingerprint=fp};
                var grants=selected.Select(Pairing.Describe).ToArray();
                var save=new SaveFileDialog{Title="选择授权文件的保存位置，确认后写入",Filter="授权文件|*.pbgrant",DefaultExt=".pbgrant",FileName="授权-"+req.Device+".pbgrant"};
                if(save.ShowDialog(window)!=true||app.Locked)return;
                if(File.Exists(save.FileName)){MessageBox.Show(window,"请使用新文件名，已有文件保持不变。");return;}
                var summary=String.Join("\n",selected.Select(x=>x.User+"@"+Book.Address(x)));
                if(MessageBox.Show(window,"请与新电脑逐字核对指纹\n"+fp+"\n\n允许 "+req.Device+" 持续登录以下账号？\n"+summary+
                    "\n\nroot 是完整管理员权限。授权会添加公钥，直到在服务器撤销。","授权前核对",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                int revision=app.sessionRevision;
                if(app.Locked||!await Hello.Verify(window,"授权新设备 "+req.Device+" 使用所选 SSH 账号")||
                    app.Locked||app.sessionRevision!=revision){if(!app.Locked)MessageBox.Show(window,"已取消，未授权。");return;}
                var failed=new List<string>();
                var progress=T("正在授权…",14,green,true);
                Add(body,progress,12);
                scroller.ScrollToEnd();
                using(var file=new FileStream(save.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    for(int i=0;i<selected.Length;i++){
                        var server=selected[i];progress.Text="正在授权 "+server.Name+"…";
                        try{
                            await Task.Run(()=>Pairing.Authorize(server,req));
                            response.Grants.Add(grants[i]);
                        }catch{failed.Add(server.Name);}
                    }
                    using(var writer=new StreamWriter(file,new System.Text.UTF8Encoding(false)))
                        writer.Write(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(response));
                }
                issued=response.Grants.Count;
                receiptPath=save.FileName;
                receiptCode=issued>0?Pairing.Digest(receiptPath):null;
                report="已确认 "+issued+" 台，共 "+selected.Length+" 台。"+
                    (failed.Count>0?"以下服务器未确认，请检查连接后用同一份申请重试。"+String.Join("、",failed)+"。":"")+
                    (issued==0?"本次文件没有可导入的记录，请勿发送。":"");
                ShowStage(Stage.Approve);
            }catch(Exception){
                ShowStage(Stage.Approve);
                MessageBox.Show(window,"授权未完整确认。检查申请、路径与连接。若已开始写入，请用同一申请重试。","请核对授权结果");
            }finally{body.IsEnabled=true;busy=false;}
        }
    }
}
