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
    void PairDevices(){
        if(syncing||connecting){status.Text="请等待连接完成。";return;}
        HidePassword();
        var w=new Window{Owner=this,Title="新电脑授权 · PortBook",Width=Math.Min(635,Width),
            Height=Math.Min(740,SystemParameters.WorkArea.Height),Background=Paint(pale),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
        var pane=new StackPanel{Margin=new Thickness(22)};w.Content=Scroll(pane);
        Add(pane,T("为另一台电脑开通 SSH",22,ink,true));
        Add(pane,T("两台电脑使用同一个 PortBook.exe。两次传文件，只传公钥和连接资料。",13,muted),6);
        var feedback=T("",13,green,true);
        var busy=false;
        w.Closing+=(s,a)=>{if(busy)a.Cancel=true;};
        Action<string,string,string,Action> step=(title,help,label,action)=>{
            var block=new StackPanel();
            Add(block,Pair(T(title,15,ink,true),B(label,action,green,"White")));
            Add(block,T(help,13,muted),8);
            Add(pane,Box(block),11);
        };
        step("1   新电脑  /  申请","为当前 Windows 用户生成专用密钥。将申请发回原电脑，保留屏幕上的指纹用于核对。","生成申请",()=>{
            var pick=new SaveFileDialog{Filter="设备申请|*.pbreq",FileName="PortBook-"+Environment.MachineName+".pbreq",DefaultExt=".pbreq"};
            if(pick.ShowDialog(w)!=true)return;
            if(File.Exists(pick.FileName))throw new IOException("请使用新的文件名。");
            if(MessageBox.Show(w,"为便于 AI 和 OpenSSH 连接，本机生成的独立密钥不设口令。同一 Windows 用户下的程序可以直接使用它。请只在可信的个人电脑上继续。","确认生成设备申请",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            var req=Pairing.Request(Pairing.LocalKey,true);
            Pairing.Write(pick.FileName,req);
            feedback.Text="申请已保存 · 请在原电脑核对公钥指纹\n"+req.Verify();
            MessageBox.Show(w,feedback.Text,"新电脑公钥指纹");
        });
        var targets=new Dictionary<CheckBox,Entry>();
        step("2   原电脑  /  批准","先勾选下方允许访问的服务器，再打开申请并核对指纹。通过 Windows Hello 后，将新公钥加入所选账号。","批准申请",async ()=>{
            if(busy)return;
            busy=true;pane.IsEnabled=false;
            try{
                var selected=targets.Where(p=>p.Key.IsChecked==true).Select(p=>p.Value).ToArray();
                if(selected.Length==0){feedback.Text="请在原电脑勾选要授权的服务器。";return;}
                var open=new OpenFileDialog{Filter="设备申请|*.pbreq"};
                if(open.ShowDialog(w)!=true)return;
                var req=Pairing.Read<DeviceRequest>(open.FileName);
                string fp=req.Verify();
                var response=new Receipt{Fingerprint=fp};
                var grants=selected.Select(Pairing.Describe).ToArray();
                var save=new SaveFileDialog{Filter="授权回执|*.pbgrant",DefaultExt=".pbgrant",FileName="授权-"+req.Device+".pbgrant"};
                if(save.ShowDialog(w)!=true)return;
                if(File.Exists(save.FileName))throw new IOException("请使用新文件名。");
                var summary=String.Join("\n",selected.Select(x=>x.User+"@"+Book.Address(x)));
                if(MessageBox.Show(w,"请与新电脑逐字核对指纹\n"+fp+"\n\n允许 "+req.Device+" 持续登录以下账号？\n"+summary+
                    "\n\nroot 是完整管理员权限。授权会添加公钥，直到在服务器撤销。","授权前核对",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                if(!await Hello.Verify(w,"授权新设备 "+req.Device+" 使用所选 SSH 账号")){feedback.Text="已取消，未授权。";return;}
                var failed=new List<string>();
                using(var file=new FileStream(save.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    for(int i=0;i<selected.Length;i++){
                        var server=selected[i];feedback.Text="正在授权 "+server.Name+"…";
                        try{
                            await Task.Run(()=>Pairing.Authorize(server,req));
                            response.Grants.Add(grants[i]);
                        }catch{failed.Add(server.Name);}
                    }
                    using(var writer=new StreamWriter(file,new System.Text.UTF8Encoding(false)))
                        writer.Write(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(response));
                }
                feedback.Text="已确认 "+response.Grants.Count+" 台。"+
                    (failed.Count>0?"未确认："+String.Join("、",failed)+"。可用同一申请重试。":"")+
                    (response.Grants.Count>0?"\n回执核对码  "+Pairing.Digest(save.FileName):"");
                MessageBox.Show(w,feedback.Text,"授权结果");
            }catch(Exception){feedback.Text="授权未完整确认。检查申请、路径与连接。若已开始写入，请用同一申请重试。";}
            finally{pane.IsEnabled=true;busy=false;}
        });
        foreach(var server in book.Items.Where(e=>e.Server&&!e.Archived)){
            var box=new CheckBox{Content=server.Name+"   "+server.User+"@"+server.Host+(server.Hold?"   ·   暂停授权":""),
                IsEnabled=!server.Hold,IsChecked=false,Foreground=Paint(ink)};
            targets.Add(box,server);Add(pane,box,10);
        }
        step("3   新电脑  /  接收","打开原电脑生成的回执。核对短码后保存服务器资料，再点「复制 SSH 命令」给本机 AI 使用。","导入回执",()=>{
            var open=new OpenFileDialog{Filter="授权回执|*.pbgrant"};
            if(open.ShowDialog(w)!=true)return;
            string digest=Pairing.Digest(open.FileName);
            var receipt=Pairing.Read<Receipt>(open.FileName);
            if(digest!=Pairing.Digest(open.FileName))throw new InvalidDataException("文件发生变化，请重新选择。");
            var records=Pairing.Prepare(receipt,Pairing.LocalKey);
            var fresh=records.Where(e=>!book.Items.Any(x=>x.Id==e.Id)).ToList();
            if(fresh.Count==0){feedback.Text="本机已有这些记录，未覆盖。";return;}
            if(MessageBox.Show(w,"核对原电脑上的回执码  "+digest+"\n\n"+String.Join("\n",fresh.Select(x=>x.User+"@"+Book.Address(x)))+
                "\n\n仅在核对码相同时导入，已有记录保持不变。","导入服务器",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            foreach(var item in fresh)Pairing.SaveHosts(item,receipt.Grants.Single(g=>g.Id==item.Id));
            book.AddServers(fresh);
            chosen=fresh[0].Id;filter=1;search.Clear();Refresh();status.Text="已导入 "+fresh.Count+" 台服务器，连接时会核对主机指纹。";
            w.Close();
        });
        Add(pane,feedback,14);
        Add(pane,T("只在自己的电脑上配对。网站账号、API、备注和原有 SSH 私钥不会转移。",12,muted),12);
        w.ShowDialog();
    }
}
