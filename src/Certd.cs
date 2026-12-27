using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public class CertdReport {
    public string domain, state, expires, task, apply, deploy, started, fetched, schedule, error;
    public string WebsiteDue, WebsiteChecked, WebsiteHost;
    public CertdReport Copy(){return (CertdReport)MemberwiseClone();}

    public static string Describe(string code){
        switch(code){
          case "active": return "有效";
          case "success": return "成功";
          case "skip": return "跳过";
          case "error": return "失败";
          case "start":case "running": return "执行中";
          case "disabled": return "已停用";
          case "expired": return "已过期";
          case "revoked": return "已吊销";
          default: return String.IsNullOrWhiteSpace(code)?"无记录":code;
        }
    }
    public string Timer(){
        var fields=(schedule??"").Split(' ');
        if(fields.Length==6&&fields[0]=="0"&&fields[3]=="*"&&fields[4]=="*"&&fields[5]=="*"){
            int h,m;
            if(Int32.TryParse(fields[2],out h)&&Int32.TryParse(fields[1],out m))return String.Format("每天 {0:00}:{1:00}",h,m);
        }
        return Describe(schedule);
    }
    public bool Warning(){return task=="error"||state!="active"||schedule=="disabled";}
    internal static string ReadNas(Entry nas,bool docker,string domain=null){
        if(nas==null||!nas.Server||nas.Archived||nas.Hold||
            (docker?!nas.DockerEnabled:string.IsNullOrEmpty(nas.CertDb)||!Book.CertName(domain)))
            throw new Exception("请检查服务器和集成设置。");
        var ssh=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH","ssh.exe");
        string command="python3 -I -B -";
        var opts=new ProcessStartInfo(ssh,"-T -o ConnectTimeout=7 "+Book.Arguments(nas)+" "+command){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        string body;
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(docker?"docker_sites.py":"certd_status.py"))
        using(var reader=new StreamReader(input))body=reader.ReadToEnd();
        // Configuration is JSON data, never interpolated into the shell command.
        string config=new JavaScriptSerializer().Serialize(new {domain=domain,db=nas.CertDb,root=nas.WebRoot,host=nas.Host});
        string encoded=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(config));
        body="import json, base64\nCONFIG=json.loads(base64.b64decode('"+encoded+"'))\n"+body;
        using(var p=Process.Start(opts)){
            var stdout=p.StandardOutput.ReadToEndAsync();
            var stderr=p.StandardError.ReadToEndAsync();
            try{p.StandardInput.Write(body);p.StandardInput.Close();}catch(IOException){}
            if(!p.WaitForExit(16000)){
                try{p.Kill();}catch(InvalidOperationException){}
                throw new Exception("服务器连接超时。");
            }
            if(p.ExitCode!=0){
                if(stderr.Result.Contains("Host key verification failed"))throw new Exception("服务器主机身份校验失败。");
                if(p.ExitCode==255)throw new Exception(NasRoute.Describe(nas)+" 连接中断，请重新同步。");
                throw new Exception(docker?"读取 Docker 或 1Panel 站点失败，已保留上次记录。":"无法只读查询 CertD，请核对挂载路径和版本。");
            }
            return stdout.Result;
        }
    }
    public static CertdReport Fetch(Entry nas,string domain){
            var output=ReadNas(nas,false,domain);
            CertdReport row;
            try{row=new JavaScriptSerializer().Deserialize<CertdReport>(output);}
            catch(Exception){throw new Exception("CertD 返回的状态格式异常。");}
            DateTime expiresAt;
            if(row==null||row.error!=null||row.domain!=domain||
               !DateTime.TryParseExact(row.expires,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out expiresAt))
                throw new Exception("找不到唯一匹配的有效证书，请核对域名和状态。");
            row.expires=LocalTime(row.expires);
            row.fetched=LocalTime(row.fetched);
            row.started=LocalTime(row.started);
            return row;
    }
    internal static string LocalTime(string value){
        if(String.IsNullOrEmpty(value))return null;
        return DateTime.ParseExact(value,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal).ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
    }
}
