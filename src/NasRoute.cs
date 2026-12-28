using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

internal static class NasRoute {
    internal static string Tail(Entry e){
        return e.TailAddress;
    }
    internal static string Describe(Entry e){
        return e.UseTail()?"Tailscale · "+e.ConnectionHost():"主地址 · "+e.Host;
    }
    internal static bool Automatic(Entry e){
        return e!=null&&e.Server&&(!String.IsNullOrEmpty(e.TailAddress)||!String.IsNullOrEmpty(e.TailName));
    }
    internal static Entry Select(Entry saved){
        return Select(saved,Probe,HasTail);
    }
    internal static Entry Select(Entry saved,Func<Entry,bool> probe,Func<bool> active){
        if(saved==null||!saved.Server)throw new Exception("请选择服务器。");
        var local=saved.Copy();local.Away=false;
        Book.Arguments(local);
        if(probe(local))return local;
        if(!Automatic(saved))throw new Exception("主机未通过 SSH 验证，请核对连接和指纹。");
        if(!active())throw new Exception("主地址无法验证服务器，电脑的 Tailscale 未连接。请从托盘连接后重试。");
        var remote=saved.Copy();remote.Away=true;
        remote.TailAddress=String.IsNullOrEmpty(saved.TailAddress)?FindPeer(saved.TailName):saved.TailAddress;
        if(!Book.TailIp(remote.TailAddress))throw new Exception("未找到唯一的在线设备，请检查两端 Tailscale 登录和设备授权。");
        if(probe(remote))return remote;
        throw new Exception("两条路径均未通过 SSH 验证。请检查服务器状态、Tailscale 和主机指纹。");
    }
    internal class Device {
        public string HostName{get;set;}
        public string OS{get;set;}
        public long UserID{get;set;}
        public bool Online{get;set;}
        public string[] TailscaleIPs{get;set;}
    }
    internal class TailState {
        public string BackendState{get;set;}
        public Device Self{get;set;}
        public Dictionary<string,Device> Peer{get;set;}
    }
    internal static string PeerAddress(TailState state,string device){
        if(state==null||state.BackendState!="Running"||state.Self==null||state.Self.UserID==0||state.Peer==null)return null;
        var peers=state.Peer.Values.Where(p=>p!=null&&p.Online&&p.UserID==state.Self.UserID&&
            String.Equals(p.HostName,device,StringComparison.OrdinalIgnoreCase)).ToArray();
        return peers.Length==1&&peers[0].TailscaleIPs!=null?peers[0].TailscaleIPs.FirstOrDefault(Book.TailIp):null;
    }
    internal static string FindPeer(string device){
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Tailscale","tailscale.exe");
        if(!File.Exists(exe))return null;
        var options=new ProcessStartInfo(exe,"status --json"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var p=Process.Start(options)){
            var output=p.StandardOutput.ReadToEndAsync();
            p.BeginErrorReadLine();
            if(!p.WaitForExit(3500)){
                try{p.Kill();}catch(InvalidOperationException){}
                return null;
            }
            if(p.ExitCode!=0)return null;
            return PeerAddress(new JavaScriptSerializer().Deserialize<TailState>(output.Result),device);
        }
    }
    internal static string OpenAuthorization(Entry nas){
        if(!Automatic(nas))throw new Exception("请核对服务器记录。");
        var local=nas.Copy();local.Away=false;
        var ssh=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH","ssh.exe");
        var args="-nT -o ConnectTimeout=5 "+Book.Arguments(local)+" tailscale status --json";
        var options=new ProcessStartInfo(ssh,args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var p=Process.Start(options)){
            var output=p.StandardOutput.ReadToEndAsync();
            p.BeginErrorReadLine();
            if(!p.WaitForExit(11000)){
                try{p.Kill();}catch(InvalidOperationException){}
                throw new Exception("请在主地址中重试。");
            }
            if(p.ExitCode!=0)throw new Exception("无法通过主地址检查服务器上的 Tailscale。");
            var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(output.Result);
            if((string)json["BackendState"]=="Running")return "服务器已连接 Tailscale，无需再次登录。";
            object link;
            string url=json.TryGetValue("AuthURL",out link)?link as string:null;
            if(url==null||!System.Text.RegularExpressions.Regex.IsMatch(url,@"\Ahttps://login\.tailscale\.com/a/[a-zA-Z0-9_-]+\z"))
                throw new Exception("服务器暂无可用的登录页面，请重新发起 Tailscale 登录。");
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            return "请在官方页面选择与电脑相同的账号，确认连接服务器。";
        }
    }
    internal static bool HasTail(){
        return NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up&&
            (n.Name.IndexOf("Tailscale",StringComparison.OrdinalIgnoreCase)>=0||n.Description.IndexOf("Tailscale",StringComparison.OrdinalIgnoreCase)>=0)
            &&n.GetIPProperties().UnicastAddresses.Any(a=>Book.TailIp(a.Address.ToString())));
    }
    static bool Probe(Entry entry){
        var ssh=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH","ssh.exe");
        string limit=entry.UseTail()?"7":"2";
        var options=new ProcessStartInfo(ssh,"-nT -o ConnectionAttempts=1 -o ConnectTimeout="+limit+" "+Book.Arguments(entry)+" true"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var p=Process.Start(options)){
            p.BeginOutputReadLine();p.BeginErrorReadLine();
            if(p.WaitForExit(entry.UseTail()?9500:3500))return p.ExitCode==0;
            try{p.Kill();}catch(InvalidOperationException){}
            return false;
        }
    }
}

public partial class PortBook {
    bool connecting;
    async void OpenNasLogin(Entry source){
        if(connecting||syncing)return;
        connecting=true;
        try{
            status.Text="正在通过主地址读取服务器的 Tailscale 登录状态…";
            status.Text=await Task.Run(()=>NasRoute.OpenAuthorization(source));
        }catch(Exception ex){status.Text=ex.GetType()==typeof(Exception)?ex.Message:"登录状态读取失败，请稍后重试。";}
        finally{connecting=false;}
    }
    async void NasAction(Entry source,Action<Entry> action){
        if(connecting||syncing){status.Text="正在连接服务器，请稍后再试。";return;}
        connecting=true;
        status.Text="正在验证服务器，优先使用主地址…";
        try{
            var route=await Task.Run(()=>NasRoute.Select(source));
            if(retired||Locked||!book.Items.Contains(source)||OwnedWindows.Count>0||chosen!=source.Id){
                status.Text="记录已变更，请重新操作。";return;
            }
            status.Text="已验证 "+NasRoute.Describe(route);
            if(action!=null)action(route);
        }catch(Exception ex){status.Text=ex.Message;}
        finally{connecting=false;}
    }
}
