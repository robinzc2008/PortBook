using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;

internal class DeviceRequest {
    public string Version,Device,PublicKey;
    public string Verify(){
        if(Version!="PB-REQUEST-1"||!Regex.IsMatch(Device??"",@"\A[A-Za-z0-9_-]{1,60}\z"))
            throw new InvalidDataException("申请格式有误，请在新电脑重新生成。");
        return Pairing.Print(PublicKey);
    }
}
internal class Grant {
    public string Id,Host,Port,User,HostKey,Tail;
    internal Entry EntryFor(string key,string print,string hosts){
        if(!Regex.IsMatch(Id??"",@"\A[a-zA-Z0-9_-]{1,64}\z")||!String.IsNullOrEmpty(Tail)&&!Book.TailIp(Tail))
            throw new InvalidDataException("服务器记录无效。");
        var e=new Entry{Id=Id,Host=Host,User=User,Port=Port,Kind="服务器",Key=key,Hosts=hosts,TailAddress=Tail,
            Name=Host,
            Role="已配对设备",HostPrint=Pairing.Print(HostKey),Fingerprint=print,NoDue=false};
        Book.Endpoint(e);

        return e;
    }
}
internal class Receipt {
    public string Version="PB-GRANTS-1",Fingerprint;
    public List<Grant> Grants=new List<Grant>();
}
internal static class Pairing {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=65536};
    internal static string LocalKey{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","portbook_community_ed25519");}}
    internal static string Print(string raw){
        if(!Regex.IsMatch(raw??"",@"\A[A-Za-z0-9+/]{68}\z"))throw new InvalidDataException("公钥格式错误。");
        byte[] blob=Convert.FromBase64String(raw);
        if(blob.Length!=51||!raw.StartsWith("AAAAC3NzaC1lZDI1NTE5AAAAI",StringComparison.Ordinal))
            throw new InvalidDataException("需要 Ed25519 公钥。");
        using(var sha=SHA256.Create())return "SHA256:"+Convert.ToBase64String(sha.ComputeHash(blob)).TrimEnd('=');
    }
    internal static string KeyTool(string tool,string args,string input){
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH",tool+".exe");
        var start=new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true};
        using(var process=Process.Start(start)){
            var result=process.StandardOutput.ReadToEndAsync();process.BeginErrorReadLine();
            if(input!=null)process.StandardInput.Write(input);
            process.StandardInput.Close();
            if(!process.WaitForExit(20000)){
                try{process.Kill();}catch(InvalidOperationException){}
                throw new IOException("操作超时，请检查连接后重试。");
            }
            if(process.ExitCode!=0)throw new IOException(tool=="ssh"?"SSH 操作未确认，请检查服务器连接与权限。":"无法生成密钥，请检查 Windows OpenSSH。");
            return result.Result.Trim();
        }
    }
    internal static DeviceRequest Request(string path,bool generate){
        Book.PathOk(path);
        if(generate&&!File.Exists(path)&&!File.Exists(path+".pub")){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            KeyTool("ssh-keygen","-q -t ed25519 -N \"\" -C PortBook -f \""+path+"\"",null);
        }
        if(!File.Exists(path)||!File.Exists(path+".pub"))throw new IOException("请在生成申请的 Windows 账户下导入，检查密钥对是否完整。");
        var parts=File.ReadAllText(path+".pub").Trim().Split(' ');
        if(parts.Length<2||parts[0]!="ssh-ed25519")throw new InvalidDataException("不支持的公钥。");
        var req=new DeviceRequest{Device=Regex.Replace(Environment.MachineName,@"[^a-zA-Z0-9_-]","_"),PublicKey=parts[1],Version="PB-REQUEST-1"};
        req.Verify();return req;
    }
    internal static T Read<T>(string path) where T:class {
        if(new FileInfo(path).Length>65536)throw new InvalidDataException("配对文件过大。");
        T item=Json.Deserialize<T>(File.ReadAllText(path,Encoding.UTF8));
        if(item==null)throw new InvalidDataException("无效的配对文件。");
        return item;
    }
    internal static void Write(string path,object item){
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(file,new UTF8Encoding(false)))writer.Write(Json.Serialize(item));
    }
    internal static string Digest(string path){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").Substring(0,16);
    }
    internal static Grant Describe(Entry e){
        if(!e.Server||e.Archived||e.Hold)throw new InvalidOperationException("此记录未通过身份核验。");
        Book.Arguments(e);
        foreach(var line in File.ReadLines(e.Hosts)){
            var parts=Regex.Split(line.Trim(),@"\s+");
            if(parts.Length>=3&&parts[0].Split(',').Contains(Book.Address(e))&&parts[1]=="ssh-ed25519"&&Print(parts[2])==e.HostPrint){
                return new Grant{Id=e.Id,Host=e.Host,User=e.User,Port=e.Port,HostKey=parts[2],Tail=e.TailAddress};
            }
        }
        throw new IOException("没有已验证的主机公钥。");
    }
    internal static void Authorize(Entry e,DeviceRequest request){
        request.Verify();
        var target=NasRoute.Automatic(e)?NasRoute.Select(e):e;
        var args="-T -o ConnectTimeout=7 "+Book.Arguments(target)+" sh -s";
        string script="set -eu\numask 077\ncd \"$HOME\"\n"+
            "test ! -L .ssh && test ! -L .ssh/authorized_keys || exit 2\nmkdir -p .ssh\n"+
            "file=.ssh/authorized_keys\ntest ! -e \"$file\" || test -f \"$file\" || exit 2\n"+
            "if ! grep -Fq ' "+request.PublicKey+" ' \"$file\" 2>/dev/null; then\n"+
            "  printf '\\n%s\\n' 'ssh-ed25519 "+request.PublicKey+" PortBook-"+request.Device+"' >> \"$file\"\nfi\n"+
            "grep -Fq ' "+request.PublicKey+" ' \"$file\"\n";
        KeyTool("ssh",args,script);
    }
    internal static List<Entry> Prepare(Receipt receipt,string key){
        string fp=Request(key,false).Verify();
        if(receipt.Version!="PB-GRANTS-1"||fp!=receipt.Fingerprint||receipt.Grants==null||
            receipt.Grants.Count<1||receipt.Grants.Count>100||receipt.Grants.Select(x=>x.Id).Distinct().Count()!=receipt.Grants.Count)
            throw new InvalidDataException("回执与本机不匹配，请核对设备和文件。");
        return receipt.Grants.Select(g=>g.EntryFor(key,fp,key+"-"+g.Id+"-"+Guid.NewGuid().ToString("N")+".hosts")).ToList();
    }
    internal static void SaveHosts(Entry e,Grant g){
        if(Print(g.HostKey)!=e.HostPrint)throw new InvalidDataException();
        using(var file=new FileStream(e.Hosts,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(file,Encoding.ASCII))writer.Write(Book.Address(e)+" ssh-ed25519 "+g.HostKey+"\n");
    }
}
