using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

public partial class PortBook {
    internal sealed partial class DesktopPanel {
        internal CheckBox idle,session,verifyView,verifyCopy,privateClip,protectApi;
        internal ComboBox idleDelay,clearDelay;
        readonly TextBlock resultNote=T("",12,amber,true);
        async void ConfirmReduction(PortBook owner,DesktopOptions next,bool run,System.Action<DesktopOptions,bool> commit){
            int revision=owner.sessionRevision;
            Root.IsEnabled=false;
            try{
                bool verified=false;
                try{verified=await Hello.Verify(Dialog,"确认降低 PortBook 安全设置");}
                catch(System.Exception){verified=false;}
                if(!Dialog.IsVisible||owner.retired||owner.Locked||owner.sessionRevision!=revision)return;
                if(!verified){
                    ShowSecurity();
                    resultNote.Text="验证未完成，设置尚未保存。";
                    resultNote.Visibility=Visibility.Visible;return;
                }
                commit(next,run);
                Dialog.DialogResult=true;
            }catch(System.Exception){
                ShowSecurity();
                resultNote.Text="未能保存，请核对账簿及本机设置后重试。";
                resultNote.Visibility=Visibility.Visible;
            }finally{Root.IsEnabled=true;}
        }
        static ComboBox Delay(string title,int[] values,int current,string unit,CheckBox owner){
            var menu=new ComboBox{ItemsSource=values.Select(n=>n+" "+unit).ToArray(),
                SelectedIndex=System.Array.IndexOf(values,current),Width=105,Padding=new Thickness(7,4,7,4)};
            menu.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsChecked"){Source=owner});
            AutomationProperties.SetName(menu,title);
            return menu;
        }
        StackPanel BuildSecurity(DesktopOptions value){
            var page=new StackPanel();
            resultNote.Visibility=Visibility.Collapsed;
            Add(page,resultNote);
            var lockPane=new StackPanel();
            Add(lockPane,Symbol("lock","自动锁定",ink,15));
            idle=Switch("未操作 PortBook 时锁定",value.IdleLock,true);
            idleDelay=Delay("空闲时长",DesktopOptions.Delays,value.IdleMinutes,"分钟",idle);
            Add(lockPane,Pair(idle,idleDelay),10);
            session=Switch("Windows 锁屏、切换用户或休眠时锁定",value.SessionLock,true);
            Add(lockPane,session,10);
            Add(lockPane,Note("解锁后可继续编辑。关闭保护或延长时限需验证 Windows Hello。"),7);
            Add(page,Box(lockPane,"White",15,14));
            var verify=new StackPanel();
            Add(verify,Symbol("shield","再次验证 Windows Hello",ink,15));
            verifyView=Switch("每次查看账号密码前验证",value.VerifyView,true);
            verifyCopy=Switch("每次复制 API Key 前验证",value.VerifyCopy,true);
            Add(verify,verifyView,12);Add(verify,verifyCopy,10);
            Add(page,Box(verify,"White",15,14),10);
            var clip=new StackPanel();
            Add(clip,Symbol("clock","剪贴板保护",ink,15));
            privateClip=Switch("复制 API Key 后自动清除",value.PrivateClipboard,true);
            clearDelay=Delay("清除倒计时",DesktopOptions.Durations,value.ClearSeconds,"秒",privateClip);
            Add(clip,Pair(privateClip,clearDelay),10);
            Add(clip,Note("同时排除 Windows 剪贴板历史和同步。只清除本次复制的密钥，第三方工具仍可能读取。"),6);
            Add(page,Box(clip,"White",15,14),10);
            var api=new StackPanel();
            protectApi=Switch("单独加密 API Key",value.ProtectApi,true);
            Add(api,protectApi);
            Add(api,Note("保存时转换全部 API 密钥，含归档。开启后仅在使用时解密，仍绑定当前 Windows 账户。"),7);
            Add(api,T("开启后旧版无法读取账簿，回退前请先在新版关闭此项并保存。",12,amber,true),6);
            Add(page,Box(api,"White",15,14),10);
            return page;
        }
        void ReadSecurity(DesktopOptions next){
            next.IdleLock=idle.IsChecked==true;next.SessionLock=session.IsChecked==true;
            next.VerifyView=verifyView.IsChecked==true;next.VerifyCopy=verifyCopy.IsChecked==true;
            next.PrivateClipboard=privateClip.IsChecked==true;next.ProtectApi=protectApi.IsChecked==true;
            next.IdleMinutes=DesktopOptions.Delays[idleDelay.SelectedIndex];
            next.ClearSeconds=DesktopOptions.Durations[clearDelay.SelectedIndex];
        }
    }
}
