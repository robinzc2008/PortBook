using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation;

public partial class PortBook {
    string GuideMarker {get{return book.PathName+".guide-v1";}}
    internal bool GuidePending {get{return !File.Exists(GuideMarker);}}
    internal void RememberGuide(){
        if(!GuidePending)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(GuideMarker));
            using(File.Open(GuideMarker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
        }catch(IOException){GuideWarning();}
        catch(UnauthorizedAccessException){GuideWarning();}
    }
    void GuideWarning(){status.Text="未能保存指引偏好，下次打开时可能再次显示。";}
    void FirstGuide(object sender,EventArgs args){
        ContentRendered-=FirstGuide;
        if(IsVisible&&GuidePending)ShowGuide();
    }
    string CountNote(){
        int archived=book.VisibleItems.Count(e=>e.Archived);
        int hidden=book.Items.Count-book.VisibleItems.Count();
        return archived+hidden==0?"当前可见的未归档记录":
            (archived>0?"已归档 "+archived+" 条":"")+(archived>0&&hidden>0?" · ":"")+
            (hidden>0?"隐藏证书 "+hidden+" 条":"");
    }
    void ShowGuide(){
        HidePassword();
        var dialog=new Window{Title="新手指引 · PortBook",FontFamily=FontFamily,Owner=this,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            Width=Math.Min(635,SystemParameters.WorkArea.Width),Height=Math.Min(564,SystemParameters.WorkArea.Height),
            ResizeMode=ResizeMode.NoResize,UseLayoutRounding=true,Background=Paint(pale)};
        Action selected=null;
        dialog.Content=GuideContent(action=>{selected=action;dialog.Close();});
        dialog.PreviewKeyDown+=(s,e)=>{if(!Locked&&e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
        dialog.ShowDialog();
        RememberGuide();
        if(selected!=null&&IsVisible)selected();
    }

    static FrameworkElement GuideChoice(string icon,string title,string description,string link,Action action){
        var copy=new StackPanel{Margin=Space(14,0,12)};
        Add(copy,T(title,16,ink,true));
        Add(copy,T(description,13,muted),5);
        var badge=Box(OverviewIcon(icon,green,20),"#DEF5EE",10,10);
        badge.VerticalAlignment=VerticalAlignment.Center;
        var row=new DockPanel();row.Children.Add(badge);
        row.Children.Add(Pair(copy,T(link+"  →",13,green,true)));
        var button=Tile(row,action,"White",16);
        AutomationProperties.SetName(button,title+"。"+description+"。"+link);
        return button;
    }
    internal FrameworkElement GuideContent(Action<Action> exit){
        var root=new DockPanel{Background=Paint(pale)};
        var head=new StackPanel{Margin=Space(24,18,24,20)};
        var step=T("",12,accent,true);
        Add(head,Pair(Brand(),step));
        var title=T("",23,"White",true);Add(head,title,14);
        var subtitle=T("",13,"#CCE2EA");Add(head,subtitle,5);
        var strip=Box(head,navy,0,0);DockPanel.SetDock(strip,Dock.Top);root.Children.Add(strip);
        var bottom=Row();
        var dismiss=B("跳过指引",()=>exit(null),"White",muted);
        var footer=Pair(dismiss,bottom);dismiss.HorizontalAlignment=HorizontalAlignment.Left;
        footer.Margin=Space(16,12,12,12);
        var bar=Box(footer,"White",0,0);DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
        var tabs=new UniformGrid{Columns=3,Margin=Space(17,15,17,0)};
        DockPanel.SetDock(tabs,Dock.Top);root.Children.Add(tabs);
        var body=new StackPanel{Margin=Space(20,4,20,10)};
        var area=Scroll(body);root.Children.Add(area);
        bool blank=book.Items.Count==0;
        int active=book.VisibleItems.Count(e=>!e.Archived);
        string[] topics={"01    本机账簿","02    日常管理","03    备份与换机"};
        Action<int> show=null;
        show=page=>{
            step.Text="新手指引     "+(page+1)+"  /  3";
            body.Children.Clear();area.ScrollToTop();
            tabs.Children.Clear();bottom.Children.Clear();
            for(int i=0;i<topics.Length;i++){
                int at=i;
                var tab=Toggle(topics[i],page==i,()=>show(at));tab.Margin=Space(3,0,3);
                if(page==i)AutomationProperties.SetItemStatus(tab,"当前步骤");
                tabs.Children.Add(tab);
            }
            string tip;
            if(page==0){
                title.Text=blank?"先选一件想做的事":"本机已保存 "+book.Items.Count+" 条记录";
                subtitle.Text=blank?"从一台服务器或一个账号开始。已有备份？点「备份与换机」。":
                    "首页显示 "+active+" 条  ·  "+CountNote()+"。打开账簿不会自动连接服务器。";
                if(blank){
                    Add(body,GuideChoice("server","记录一台服务器","先记下地址和到期时间，SSH 私钥可以稍后配置。","添加服务器",
                        ()=>exit(()=>{Navigate(1);Edit(null);})),10);
                    Add(body,GuideChoice("key","保存网站或应用账号","填写登录地址、用户名和密码。以后可以按网站名查找。","添加账号",
                        ()=>exit(()=>EditAccount(null))),10);
                }else{
                    Add(body,GuideChoice("grid","从首页看近期安排","在「近期到期」登记续费或检查证书。可在设置中心切换首页布局。","看概览",
                        ()=>exit(()=>Navigate(Home))),10);
                    Add(body,GuideChoice("key","找回登录资料","在账号列表查看哪些密码已录入。点击记录查看登录地址和账号详情。","看账号",
                        ()=>exit(()=>Navigate(Accounts))),10);
                }
                tip="离开前请锁定到托盘或退出。设置中心可开启到期提醒、查看使用帮助。";
            }else if(page==1){
                title.Text="搜索、收藏和快捷操作";
                subtitle.Text="在首页按 Ctrl + F 搜索全部可见资产。在分类里搜索时，只查当前目录。";
                Add(body,GuideChoice("search","按分组或标签搜索","按 Ctrl + G 给资产分组、添加标签。搜索时用空格组合关键词。","试试搜索",
                    ()=>exit(()=>{Navigate(0);FindRecords();})),10);
                Add(body,GuideChoice("star","把常用资产放到首页","点详情页星标或按 Ctrl + D 收藏。Ctrl + K 打开快捷操作。","我的收藏",
                    ()=>exit(()=>Navigate(Favorites))),10);
                tip="要同步容器？在服务器详情中打开「配置服务与连接」，启用 Docker 后再点击「同步 Docker」。";
            }else{
                title.Text="换电脑时，先授权再恢复";
                subtitle.Text="只想保存资产资料？直接创建备份即可。需要 SSH 连接时，再办理设备授权。";
                Add(body,GuideChoice("laptop","让新电脑连服务器","新电脑发申请，原电脑批准，再到新电脑导入回执。","打开授权",
                    ()=>exit(()=>PairDevices())),10);
                Add(body,GuideChoice("backup","备份或恢复资产资料","用独立口令保存备份。恢复前可预览差异，已有记录会保留。",blank?"验证与恢复":"打开备份",
                    ()=>exit(()=>OpenBackup(blank))),10);
                tip="请单独保管密码、API 密钥、SSH 私钥和备注。资产备份不包含这些内容。";
            }
            Add(body,T(tip,13,page==2?amber:muted),13);
            dismiss.Content=page==2?"关闭":"跳过指引";
            if(page>0)Add(bottom,B("上一步",()=>show(page-1)));
            var next=B(page==2?"完成":"下一步  →",()=>{if(page==2)exit(null);else show(page+1);},green,"White");
            next.MinWidth=104;next.IsDefault=true;Add(bottom,next);
            if(root.IsLoaded)next.Focus();
            Appearance.Enter(body);
        };
        show(0);
        return root;
    }
}
