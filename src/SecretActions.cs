using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class PortBook {
    bool checkingSecret;
    int sessionRevision;
    bool Locked {get{return desktop!=null&&desktop.Locked;}}
    static bool AcceptSecret(bool required,bool verified,int started,int current,bool locked){
        return !locked&&started==current&&(!required||verified);
    }
    bool StillCurrent(Entry entry,Button command,int revision){
        return !retired&&!Locked&&revision==sessionRevision&&IsActive&&IsEnabled&&command.IsVisible&&
            chosen==entry.Id&&book.Items.Contains(entry)&&!String.IsNullOrEmpty(entry.Secret);
    }
    async Task<bool> AllowSecret(Entry entry,Button command,bool copy){
        if(checkingSecret||Locked||retired)return false;
        var revision=sessionRevision;
        var policy=desktop==null?new DesktopOptions():desktop.Policy;
        if(desktop!=null&&desktop.SettingsUnavailable){
            status.Text="安全设置读取失败，请先恢复本机设置。";return false;
        }
        checkingSecret=true;
        try{
            string prompt=copy?(policy.PrivateClipboard?
                "将 API Key 复制到剪贴板？预计 "+policy.ClearSeconds+" 秒后清除。其他应用仍可能读取。":
                "将密钥复制到系统剪贴板？剪贴板历史和同步可能保留副本。"):
                "显示 "+entry.Name+" 的密码 15 秒？请确认周围无人旁观，且未共享屏幕。";
            if(MessageBox.Show(this,prompt,"PortBook",MessageBoxButton.YesNo,MessageBoxImage.Question,
                MessageBoxResult.No)!=MessageBoxResult.Yes||!StillCurrent(entry,command,revision))return false;
            bool required=copy?policy.VerifyCopy:policy.VerifyView;
            bool verified=false;
            if(required){
                verified=await Hello.Verify(this,copy?"复制 PortBook API 密钥":"查看 PortBook 账号密码");
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
            if(!AcceptSecret(required,verified,revision,sessionRevision,Locked)){
                status.Text="验证未通过或已取消，操作已停止。";return false;
            }
            return StillCurrent(entry,command,revision);
        }finally{checkingSecret=false;}
    }
    async void CopyApi(Entry entry,Button button){
        try{
            if(!await AllowSecret(entry,button,true))return;
            if(desktop!=null&&desktop.Policy.PrivateClipboard){
                int seconds=desktop.Policy.ClearSeconds;
                desktop.clipboard.Copy(this,entry.ApiValue(),seconds);
                status.Text="API Key 已复制 · 已排除系统历史与同步，"+seconds+" 秒后清除。";
            }else CopyValue(entry.ApiValue());
        }catch(Exception){status.Text="复制未完成，请检查系统验证和剪贴板状态后重试。";}
    }
    internal sealed partial class DesktopHost {
        internal DesktopOptions Policy {get{return store.Current;}}
        internal bool SettingsUnavailable {get{return store.Unavailable;}}
        internal bool Locked {get{return shield!=null;}}
        internal readonly PrivateClipboard clipboard=new PrivateClipboard();
        internal static void SavePreferences(DesktopStore store,Book book,DesktopOptions options){
            var previous=store.Current;
            store.Store(options);
            try{book.SetApiProtection(options.ProtectApi);}
            catch{
                store.Store(previous);
                throw new InvalidOperationException("密钥转换未完成，已保留原账簿。请检查本机用户和数据目录。");
            }
        }
    }
}
