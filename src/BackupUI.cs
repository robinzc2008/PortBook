using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using Microsoft.Win32;

public partial class PortBook {
    void BackupDialog(){OpenBackup(false);}
    void OpenBackup(bool restore){
        if(connecting||syncing){status.Text="请等待当前连接或同步结束后再打开备份。";return;}
        HidePassword();
        var dialog=new Window{Owner=this,Title="备份与恢复 · PortBook",FontFamily=FontFamily,
            Width=Math.Min(650,SystemParameters.WorkArea.Width),Height=Math.Min(725,SystemParameters.WorkArea.Height),
            MinWidth=Math.Min(470,SystemParameters.WorkArea.Width),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Paint(pale),ShowInTaskbar=false,UseLayoutRounding=true};
        var panel=new BackupPanel(this,dialog,restore);
        dialog.Content=panel.Root;
        dialog.ShowDialog();
    }

    internal sealed class BackupPanel {
        readonly PortBook app;
        readonly Window dialog;
        readonly StackPanel body=new StackPanel{Margin=new Thickness(23,20,23,24)};
        internal readonly ScrollViewer Root;
        readonly TextBlock feedback=T("",13,amber,true);
        bool busy;
        PasswordBox phrase,again;
        const string format="PortBook 加密备份 (*.pbbackup)|*.pbbackup";
        internal BackupPanel(PortBook app,Window dialog,bool restore){
            this.app=app;this.dialog=dialog;
            Root=Scroll(body);
            dialog.Closing+=(s,a)=>{if(busy)a.Cancel=true;};
            dialog.Closed+=(s,a)=>{ClearInputs();body.Children.Clear();};
            Mode(restore);
        }
        void ClearInputs(){
            if(phrase!=null)phrase.Clear();
            if(again!=null)again.Clear();
        }
        void Header(bool restore){
            ClearInputs();body.Children.Clear();Root.ScrollToTop();feedback.Text="";
            Add(body,T("备份与恢复",23,ink,true));
            Add(body,T("把加密备份保存在自己选择的位置，也可以带到另一台 Windows 电脑。",13,muted),5);
            var tabs=new UniformGrid{Columns=2};
            Add(tabs,B("创建备份",()=>{if(restore)Mode(false);},restore?"#DEE9EF":navy,restore?ink:"White"));
            Add(tabs,B("验证与恢复",()=>{if(!restore)Mode(true);},restore?navy:"#DEE9EF",restore?"White":ink));
            Add(body,tabs,17);
        }
        static PasswordBox Input(Panel target,string label){
            Add(target,T(label,13,muted,true),11);
            var box=new PasswordBox{MaxLength=256,Padding=Space(10,9,10,9)};
            System.Windows.Automation.AutomationProperties.SetName(box,label);
            Add(target,box,5);return box;
        }
        static FrameworkElement Inventory(List<Entry> rows){
            var strip=new UniformGrid{Columns=4};
            foreach(string type in new[]{"服务器","账号密码","证书","API"}){
                var cell=new StackPanel();
                Add(cell,T(type,12,muted));
                Add(cell,T(rows.Count(x=>x.Kind==type).ToString(),21,ink,true),3);
                Add(strip,cell);
            }
            return strip;
        }
        void Notify(string text,bool problem=true){
            feedback.Foreground=Paint(problem?amber:green);
            feedback.Text=text;Root.ScrollToEnd();
        }
        void Mode(bool restore){
            Header(restore);
            if(restore)RestorePage();else ExportPage();
            Add(body,feedback,12);
        }
        void RestorePage(){
            var info=new StackPanel();
            Add(info,Symbol("backup","从文件验证或恢复账簿",green,16));
            Add(info,T("先验证文件和口令，预览记录数量、备份时间与冲突情况。仅验证时，在预览页关闭窗口即可。",13,muted),9);
            Add(body,Box(info),13);
            var panel=new StackPanel();
            Add(panel,T("选择可信的 PortBook 备份",16,ink,true));
            string path=null;
            var filename=Line("尚未选择文件",13,muted);
            Add(panel,Pair(filename,B("选择文件",()=>{
                var pick=new OpenFileDialog{Filter=format,CheckFileExists=true};
                if(pick.ShowDialog(dialog)!=true)return;
                path=pick.FileName;filename.Text=Path.GetFileName(path);filename.ToolTip=path;
                phrase.Clear();feedback.Text="";phrase.Focus();
            })),11);
            phrase=Input(panel,"创建备份时使用的口令");
            Add(panel,B("验证并预览",()=>Review(path),green,"White"),16);
            Add(body,Box(panel),13);
            Add(body,T("如需从原电脑获取 SSH 授权，请先完成「让新电脑连服务器」，再恢复备份。已配对的服务器沿用本机记录。",13,muted),13);
        }
        void Lock(bool state){
            busy=state;body.IsEnabled=!state;
        }
        async void Review(string path){
            if(busy)return;
            if(path==null){Notify("先选择 .pbbackup 文件。");return;}
            if(phrase.SecurePassword.Length==0){Notify("请输入备份口令。");return;}
            Lock(true);Notify("正在校验文件和口令…",false);
            try{
                string password=phrase.Password;
                phrase.Clear();
                var data=await Task.Run(()=>BackupFile.Read(path,password));
                password=null;
                Preview(data,new RestorePlan(app.book,data.Rows));
            }catch(UnauthorizedAccessException){Notify("没有读取权限，请检查文件位置。");}
            catch(IOException){Notify("文件无法读取，可能不完整、格式不支持或已被占用。");}
            catch(Exception){Notify("验证未通过。请检查口令和文件是否完整。本机没有更改。");}
            finally{Lock(false);}
        }
        internal void Preview(BackupData data,RestorePlan plan){
            ClearInputs();body.Children.Clear();Root.ScrollToTop();
            Add(body,T("恢复预览",23,ink,true));
            Add(body,T("文件验证通过，本机账簿尚未更改。可直接关闭窗口。",13,green,true),7);
            var card=new StackPanel();
            Add(card,T("备份内容    ·    "+plan.Total+" 条",16,ink,true));
            Add(card,T(data.Created.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+"  ·  本机时间",12,muted),6);
            Add(card,Inventory(data.Rows),16);
            Add(card,T(data.Description,13,muted),10);
            Add(card,T("含归档记录 "+data.Rows.Count(x=>x.Archived)+" 条，沿用本机证书显示偏好。",12,muted),6);
            Add(body,Box(card),14);
            var results=new StackPanel();
            Add(results,T("写入本机的变更",16,ink,true));
            Add(results,Pair(T("新增记录",13),T(plan.Pending.Count.ToString(),17,green,true)),10);
            Add(results,Pair(T("已有相同编号，保留本机版本",13),T(plan.Existing.ToString(),17,ink,true)),8);
            Add(results,Pair(T("服务器地址或账号冲突，连同关联记录跳过",13),T(plan.Blocked.ToString(),17,amber,true)),8);
            var servers=plan.Pending.Where(x=>x.Server&&!x.Archived).ToList();
            if(servers.Count>0){
                var names=new StackPanel();
                foreach(var item in servers)
                    Add(names,Line(item.Name+"    "+item.User+"@"+Book.Address(item),13,ink),6);
                var hint="有 "+servers.Count+" 台服务器需在本机配置 SSH";
                Add(results,new Expander{Header=T(hint,13,amber,true),Content=names},12);
                Add(results,T("有本机密钥可在恢复后编辑服务器。若需原电脑授权，请先关闭此页，完成配对后重新预览。",12,muted),5);
            }
            if(plan.Pending.Count>0){
                var names=new StackPanel();
                foreach(var item in plan.Pending.Take(50))
                    Add(names,Line(item.Kind+"    "+item.Name,13,ink),6);
                var detail=new Expander{Header=T(plan.Pending.Count>50?"查看前 50 条新增记录":"查看新增记录",13,green,true),Content=names};
                Add(results,detail,10);
            }
            Add(body,Box(results),12);
            Add(body,T("不同编号的同名记录会分别保留。仅恢复自己创建或来源可信的文件。",12,muted),12);
            var row=Row();
            if(plan.Pending.Count>0)Add(row,B("确认新增 "+plan.Pending.Count+" 条",()=>Apply(plan),green,"White"));
            Add(row,B("改选文件",()=>Mode(true)));Add(row,B("关闭",dialog.Close));
            Add(body,row,14);
            feedback.Text="";Add(body,feedback,10);
        }
        void ExportPage(){
            var items=app.book.Items;
            var card=new StackPanel();
            Add(card,Pair(T("本机资产",16,ink,true),T("共 "+items.Count+" 条",13,green,true)));
            Add(card,Inventory(items),12);
            Add(card,T("含归档和隐藏证书。保存地址、账号名、计费及服务配置。",12,muted),10);
            Add(body,Box(card),14);
            var form=new StackPanel();
            Add(form,T("加密资产资料",16,ink,true));
            Add(form,T("排除密码、API 密钥、备注、SSH 私钥、指纹和本机文件路径。请检查名称等普通字段中是否误填敏感信息。",13,muted),7);
            phrase=Input(form,"独立备份口令 · 至少 12 个字符");
            again=Input(form,"再次输入口令");
            Add(form,Box(T("请单独保管口令。忘记后无法恢复备份，Windows PIN 也无法代替口令。",12,amber),"#FFF1E2",10,7),12);
            var create=B("选择位置并创建加密备份",ExportFile,green,"White");
            create.IsEnabled=items.Count>0;
            Add(form,create,13);
            if(items.Count==0)Add(form,T("账簿为空。可先新增记录，或切换至「验证与恢复」。",12,muted),9);
            Add(body,Box(form),13);
        }
        async void ExportFile(){
            if(busy||app.book.Items.Count==0)return;
            string password=phrase.Password;
            try{BackupFile.RequirePhrase(password);}catch(ArgumentException e){Notify(e.Message);return;}
            if(password!=again.Password){Notify("两次输入的口令不同，请重新核对。");return;}
            var pick=new SaveFileDialog{Title="保存加密备份，请使用新文件名",Filter=format,DefaultExt=".pbbackup",
                FileName="PortBook-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".pbbackup"};
            if(pick.ShowDialog(dialog)!=true||app.Locked)return;
            string path=pick.FileName;
            if(File.Exists(path)){Notify("文件已存在。请选择其他文件名，已有备份会保留。");return;}
            Lock(true);Notify("正在创建并回读校验…",false);
            try{
                var data=BackupData.Capture(app.book.Items);
                ClearInputs();
                await Task.Run(()=>{
                    BackupFile.Write(path,password,data);
                    var check=BackupFile.Read(path,password);
                    if(!check.Rows.Select(x=>x.Id).SequenceEqual(data.Rows.Select(x=>x.Id)))throw new InvalidDataException();
                });
                password=null;
                Notify("已保存并验证 "+data.Rows.Count+" 条记录。文件位置\n"+path,false);
            }catch(UnauthorizedAccessException){Notify("无法写入该位置，请选择可写文件夹。");}
            catch(Exception){Notify("未能完成备份校验。请核对资料、文件扩展名和保存位置，勿使用未通过校验的文件。");}
            finally{password=null;ClearInputs();Lock(false);}
        }
        void Apply(RestorePlan plan){
            if(busy||plan.Pending.Count==0)return;
            if(!plan.Current(app.book)){Notify("账簿已变化，请重新验证文件。");return;}
            if(MessageBox.Show(dialog,"将新增 "+plan.Pending.Count+" 条记录，保留本机全部已有记录。继续吗？",
                "确认恢复",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(app.Locked)return;
            try{app.book.ApplyRestore(plan);}
            catch(Exception){Notify("未能保存。请检查本机数据目录和剩余空间，再重新验证文件。");return;}
            app.Navigate(Home);
            app.status.Text="已新增 "+plan.Pending.Count+" 条，已有记录未覆盖。"+
                (plan.Pending.Any(x=>x.Kind=="证书")&&!app.book.CertificatesEnabled?"勾选「显示网站证书」查看证书。":"")+
                (plan.Pending.Any(x=>x.Server&&!x.Archived)?"新增服务器请配置本机 SSH。":"");
            dialog.Close();
        }
    }
}
