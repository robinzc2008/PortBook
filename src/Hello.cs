using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Windows.Foundation;
using Windows.Security.Credentials.UI;

internal static class Hello {
    [ComImport,Guid("39E050C3-4E74-441A-8DC0-B81104DF949C"),InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
    interface IVerifier {
        [return:MarshalAs(UnmanagedType.Interface)]
        object RequestVerificationForWindowAsync(IntPtr hwnd,[MarshalAs(UnmanagedType.HString)]string message,ref Guid iid);
    }
    internal static async Task<bool> Verify(Window owner,string message){
        var available=await UserConsentVerifier.CheckAvailabilityAsync();
        if(available!=UserConsentVerifierAvailability.Available)
            throw new InvalidOperationException("Windows Hello 暂不可用。请在 Windows 设置 → 账户 → 登录选项中检查 PIN。");
        var verifier=(IVerifier)WindowsRuntimeMarshal.GetActivationFactory(typeof(UserConsentVerifier));
        var guid=new Guid("fd596ffd-2318-558f-9dbe-d21df43764a5");
        var op=(IAsyncOperation<UserConsentVerificationResult>)verifier.RequestVerificationForWindowAsync(
            new WindowInteropHelper(owner).Handle,message,ref guid);
        return await op==UserConsentVerificationResult.Verified;
    }
}

public partial class PortBook {
    static Window UnlockView(out TextBlock hint,out StackPanel row){
        var gate=new Window{Title="PortBook  ·  解锁",Width=445,Height=340,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Paint(navy),
            FontFamily=new System.Windows.Media.FontFamily("Microsoft YaHei UI")};
        var pane=new StackPanel{Margin=new Thickness(30,25,30,18)};gate.Content=pane;
        Add(pane,Pair(Brand(),Box(OverviewIcon("lock",accent,20),"#1D4557",10,11)));
        Add(pane,T("解锁本机账簿",24,"White",true),20);
        hint=T("请在 Windows 安全窗口使用 PIN、指纹或人脸。",13,"#C6DFEB");
        hint.MinHeight=54;Add(pane,hint,8);
        row=Row();Add(pane,row,14);
        return gate;
    }
    static bool Unlock(){
        TextBlock hint;StackPanel row;
        var gate=UnlockView(out hint,out row);
        Button retry=null;bool passed=false;
        Action check=async ()=>{
            if(!retry.IsEnabled)return;
            retry.IsEnabled=false;hint.Text="请在 Windows 安全窗口完成验证。";
            try{
                if(await Hello.Verify(gate,"解锁 PortBook 本机账簿")&&gate.IsVisible){
                    passed=true;gate.DialogResult=true;return;
                }
                hint.Text="验证已取消或未通过，账簿仍处于锁定状态。";
            }catch(Exception ex){
                hint.Text=ex is InvalidOperationException?ex.Message:"无法启动 Windows Hello，请检查登录选项。错误码 "+ex.HResult.ToString("X8");
            }finally{retry.IsEnabled=true;}
        };
        retry=B("使用 Windows Hello",check,accent,navy);retry.IsDefault=true;Add(row,retry);
        var quit=B("退出",gate.Close,"#244457","White");quit.IsCancel=true;Add(row,quit);
        gate.ContentRendered+=(s,a)=>check();
        return gate.ShowDialog()==true&&passed;
    }
}
