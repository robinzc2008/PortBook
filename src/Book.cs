using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

public partial class Entry {
    public string Id, Kind, Name, Host, User, Port, Role, Key, Hosts, Fingerprint, HostPrint, Provider, Notes, Checked, Price, Cycle, Due, Secret;
    public string Auto="待确认";
    public bool Hold, NoDue, Archived;
    public string TailAddress, TailName, Portal, WebRoot, CertDb, CertDomain, SourceId, Exclude;
    public bool DockerEnabled;
    [System.Web.Script.Serialization.ScriptIgnore]
    public bool Away;
    public bool UseTail(){return Server&&Away;}
    public string ConnectionHost(){return UseTail()?TailAddress:Host;}
    public CertdReport Certd;
    public bool Linked {get{return Kind=="证书"&&!String.IsNullOrEmpty(SourceId)&&!String.IsNullOrEmpty(CertDomain);}}
    public Entry Copy(){return (Entry)MemberwiseClone();}
    public bool Server { get { return Kind=="服务器"; } }
    public bool Api { get { return Kind=="API"; } }
    public bool Account { get { return Kind=="账号密码"; } }
    public void SetPassword(string value){
        if(!Account)throw new InvalidOperationException();
        if(!String.IsNullOrEmpty(value)){Secret=Convert.ToBase64String(Book.Seal(value));ResetResult();}
    }
    public string RevealPassword(){
        if(!Account||Archived||String.IsNullOrEmpty(Secret))throw new InvalidOperationException();
        return Book.Open(Convert.FromBase64String(Secret));
    }
    public string ProviderLabel(){return Provider;}
    public string OfficialSite(){
        if(!Server||Archived||String.IsNullOrWhiteSpace(Portal))return null;
        Uri u;
        return Uri.TryCreate(Portal,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo==""&&u.Query==""&&u.Fragment==""?u.AbsoluteUri:null;
    }
    public int Days {
        get {DateTime d;return !NoDue && DateTime.TryParseExact(Due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)?(d.Date-DateTime.Today).Days:int.MaxValue;}
    }
    public string TimeLabel {
        get {int n=Days;return NoDue?"无固定期限":n==int.MaxValue?"待补日期":n<0?"已过期 "+(-n)+" 天":n==0?"今天到期":"剩余 "+n+" 天";}
    }
    public bool Attention {get{return !Archived && (Hold||(Linked&&Certd!=null&&Certd.Warning())||(!NoDue&&(Days<=30||Days==int.MaxValue)));}}
}
public partial class Book {
    public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PortBook","Community");
    public readonly string PathName;
    public List<Entry> Items;
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    public Book(string path){PathName=path;}
    public bool CertificatesEnabled {get;private set;}
    internal event Action Changed;
    void NotifyChange(){if(Changed!=null)Changed();}
    string PreferencesPath {get{return PathName+".certificates";}}
    public void ShowCertificates(bool enabled){
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        File.WriteAllText(PreferencesPath,enabled?"on":"off");
        CertificatesEnabled=enabled;
        NotifyChange();
    }
    public IEnumerable<Entry> VisibleItems {
        get{return Items.Where(e=>CertificatesEnabled||e.Kind!="证书");}
    }
    public IEnumerable<Entry> Upcoming {
        get{return VisibleItems.Where(e=>!e.Account&&!e.Archived&&e.Days>=0&&e.Days<int.MaxValue);}
    }
    public static byte[] Seal(string value){
        byte[] data=Encoding.UTF8.GetBytes(value);
        try{return ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser);}
        finally{Array.Clear(data,0,data.Length);}
    }
    public static string Open(byte[] data){
        byte[] clear=ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(clear);}finally{Array.Clear(clear,0,clear.Length);}
    }
    public void Load(){
        CertificatesEnabled=File.Exists(PreferencesPath)&&File.ReadAllText(PreferencesPath)=="on";
        ReadLedger(File.Exists(PathName)?Open(File.ReadAllBytes(PathName)):"[]");
    }
    public void Put(Entry e){
        var next=Items.ToList();
        int at=next.FindIndex(x=>x.Id==e.Id);
        if(at<0)next.Add(e);else next[at]=e;
        Commit(next);
    }
    void Commit(List<Entry> next){
        WriteLedger(next,ProtectedApi);
        NotifyChange();
    }
    void WriteLedger(List<Entry> next,bool protect){
        if(next.Any(e=>e.Api&&!String.IsNullOrEmpty(e.Secret)&&e.ApiWrapped!=protect))
            throw new InvalidDataException("密钥格式已变更，请重新打开记录。");
        string json=protect?Json.Serialize(new ProtectedLedger{Format=LedgerFormat,Rows=next}):Json.Serialize(next);
        byte[] bytes=Seal(json);
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        string tmp=PathName+".new";
        File.WriteAllBytes(tmp,bytes);
        if(File.Exists(PathName))File.Replace(tmp,PathName,PathName+".previous");
        else File.Move(tmp,PathName);
        Items=next;
        ProtectedApi=protect;
    }
    public static string ReadPrint(string path,bool host,string addr){
        if(!File.Exists(path))return null;
        foreach(string line in File.ReadLines(path)){
            string[] p=Regex.Split(line.Trim(),@"\s+");
            int i=host?1:0;
            if(p.Length<2+i||!p[i].StartsWith("ssh-")&&!p[i].StartsWith("ecdsa-"))continue;
            if(host && (!p[0].Split(',').Contains(addr)||p[1]!="ssh-ed25519"))continue;
            using(var hash=SHA256.Create())return "SHA256:"+Convert.ToBase64String(hash.ComputeHash(Convert.FromBase64String(p[1+i]))).TrimEnd('=');
        }
        return null;
    }
    public static bool ValidHost(string s){
        return !String.IsNullOrEmpty(s)&&s.Length<=253&&s.Split('.').All(x=>Regex.IsMatch(x,@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z"));
    }
    public static string PathOk(string p){
        if(p==null||!Regex.IsMatch(p,@"\A[A-Za-z]:[\\/][\p{L}\p{N}_. /\\-]+\z")||p.EndsWith(@"\")||p.EndsWith("/"))throw new Exception("请选择本机文件，路径仅支持文字、数字、空格、点、下划线和短横线。");
        return Path.GetFullPath(p);
    }
    public static string Address(Entry e){return e.Port=="22"?e.Host:"["+e.Host+"]:"+e.Port;}
    public static void Endpoint(Entry e){
        ushort n;
        if(!ValidHost(e.Host)||!Regex.IsMatch(e.User??"",@"\A[a-zA-Z_][a-zA-Z0-9_.-]*\z")||!ushort.TryParse(e.Port,out n)||n==0||n.ToString()!=e.Port)throw new Exception("请检查 IPv4 或域名、用户名和端口。");
    }
    public static bool TailIp(string input){
        System.Net.IPAddress ip;
        if(!System.Net.IPAddress.TryParse(input,out ip)||ip.ToString()!=input)return false;
        var bytes=ip.GetAddressBytes();
        return bytes.Length==4&&bytes[0]==100&&bytes[1]>=64&&bytes[1]<=127;
    }
    public static string Arguments(Entry e){
        if(e.Hold||e.Archived)throw new Exception("连接已锁定。请先核实服务器身份。");
        Endpoint(e);
        if(String.IsNullOrWhiteSpace(e.Key)||String.IsNullOrWhiteSpace(e.Hosts))
            throw new Exception("请在「编辑」中选择 SSH 私钥和主机信任文件。");
        string key=PathOk(e.Key),hosts=PathOk(e.Hosts);
        if(!File.Exists(key)||!File.Exists(hosts))throw new Exception("未找到密钥或主机信任文件。请检查本机路径。");
        if(String.IsNullOrEmpty(e.Fingerprint)||ReadPrint(key+".pub",false,null)!=e.Fingerprint)throw new Exception("登录公钥缺失或指纹与记录不符。");
        if(String.IsNullOrEmpty(e.HostPrint)||ReadPrint(hosts,true,Address(e))!=e.HostPrint)throw new Exception("主机信任文件中缺少匹配的 ED25519 指纹。");
        if(e.UseTail()&&!TailIp(e.TailAddress))
            throw new Exception("请核对 Tailscale IPv4。");
        string route=e.UseTail()?"-o HostKeyAlias="+Address(e)+" ":"";
        return "-F none -o BatchMode=yes -o IdentitiesOnly=yes -o IdentityAgent=none -o StrictHostKeyChecking=yes -o UpdateHostKeys=no -o HostKeyAlgorithms=ssh-ed25519 -o GlobalKnownHostsFile=none -o \"UserKnownHostsFile='"+hosts.Replace('\\','/')+"'\" -i \""+key+"\" "+route+"-p "+e.Port+" "+e.User+"@"+e.ConnectionHost();
    }
    public static string CheckCertificate(string host){
        if(!ValidHost(host))throw new Exception("请输入实际访问的域名。");
        using(var client=new TcpClient()){
            var result=client.BeginConnect(host,443,null,null);
            if(!result.AsyncWaitHandle.WaitOne(8000))throw new TimeoutException("网络超时");
            client.EndConnect(result);
            client.ReceiveTimeout=client.SendTimeout=8000;
            using(var tls=new SslStream(client.GetStream(),false)){
                try{
                    tls.AuthenticateAsClient(host,null,System.Security.Authentication.SslProtocols.None,false);
                }catch(System.Security.Authentication.AuthenticationException ex){
                    throw new Exception("TLS 握手失败，请检查网站证书、域名和系统时间。"+ex.GetBaseException().Message,ex);
                }
                using(var cert=new X509Certificate2(tls.RemoteCertificate))
                    return cert.NotAfter.ToLocalTime().ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            }
        }
    }
    public string Calendar(){
        var sb=new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//PortBook//Desktop//CN\r\n");
        foreach(var e in Upcoming){
            string name=e.Name.Replace("\\","\\\\").Replace(",","\\,").Replace(";","\\;").Replace("\r","").Replace("\n"," ");
            sb.Append("BEGIN:VEVENT\r\nUID:"+e.Id+"@portbook.local\r\nDTSTAMP:"+DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'")+"\r\nDTSTART;VALUE=DATE:"+e.Due.Replace("-","")+"\r\nSUMMARY:"+name+" 到期\r\n");
            foreach(int days in new[]{30,7,1})sb.Append("BEGIN:VALARM\r\nACTION:DISPLAY\r\nDESCRIPTION:到期提醒\r\nTRIGGER:-P"+days+"D\r\nEND:VALARM\r\n");
            sb.Append("END:VEVENT\r\n");
        }
        return sb.Append("END:VCALENDAR\r\n").ToString();
    }
}
