using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Controls;

public partial class Entry {
    public string Container,ImageName,ContainerState,LastSync,Detected,OverrideNeed,LoginResult,ResultTime;
    public string ProxyUrl;
    public string LastDockerRoute;
    public bool ManualUrl;
    public string Requirement(){return OverrideNeed??(Detected=="待确认"?"需密码":Detected)??"需密码";}
    public bool AutoSite(){return !ManualUrl&&!String.IsNullOrEmpty(ProxyUrl)&&Host==ProxyUrl;}
    public void ApplySite(string url){
        if(!ManualUrl&&(String.IsNullOrEmpty(Host)||Host==ProxyUrl)){
            if((Host??"")!=(url??""))ResetResult();
            Host=url;
        }else ManualUrl=true;
        ProxyUrl=url;
    }
    public void ResetResult(){LoginResult=null;ResultTime=null;}
    public string ResultLabel(){
        if(Requirement()=="无需密码")return "不适用";
        return String.IsNullOrEmpty(Secret)?"未验证":LoginResult??"未验证";
    }
}

public partial class Book {
    static string Identify(string image,string name,out string need){
        need="需密码";
        switch(image){
            case "certd":return "CertD";
            case "halo":case "halo-pro":return "Halo";
            case "maxkb":return "MaxKB";
            case "sun-panel":return "Sun-Panel";
            case "alist":return "Alist";
            case "lsky-pro":case "lsky-pro-docker":return "Lsky Pro";
            case "frpc":need="无需密码";return "FRPc";
            case "siyuan":return "思源笔记";
            default:return name;
        }
    }
    public int MergeDocker(Entry source,string output,string route=null){
        if(source==null||!Items.Contains(source)||!source.Server||!source.DockerEnabled||source.Hold||source.Archived)throw new InvalidOperationException("请确认 Docker 数据源。");
        var excluded=new HashSet<string>((source.Exclude??"").Split(new[]{',','，',' '},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
        var rows=new HashSet<string>(StringComparer.Ordinal);
        var next=Items.ToList();
        string when=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        int count=0;
        foreach(var line in output.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
            var f=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(f.Length!=4||!Regex.IsMatch(f[0],@"^[A-Za-z0-9][\w.-]*$")||!rows.Add(f[0])||!Regex.IsMatch(f[2],@"^[a-z]+$")||
               (f[3]!="-"&&!Book.ValidHost(f[3])))
                throw new Exception("容器列表格式异常，未保存。");
            string url=f[3]=="-"?null:"https://"+f[3];
            string name=f[0],image=f[1].Split('@')[0].Split('/').Last().Split(':')[0].ToLowerInvariant();
            if(image=="sha256"||Regex.IsMatch(image,"^[a-f0-9]{12,64}$"))image="";
            string need;
            string app=Identify(image,name,out need);
            if(image=="frpc"&&url!=null)need="需密码";
            if(excluded.Contains(name)||excluded.Contains(image))continue;
            count++;
            var linked=next.Where(x=>x.Account&&x.SourceId==source.Id&&x.Container==name).ToList();
            if(linked.Count==0){
                var fresh=new Entry{Kind="账号密码",Id=Guid.NewGuid().ToString("N"),Name=app,Role="Docker",NoDue=true,SourceId=source.Id};
                next.Add(fresh);linked.Add(fresh);
            }
            foreach(var item in linked){
                var n=item.Copy();
                if(n.Container!=name||n.ImageName!=image||(n.Detected!=need&&n.OverrideNeed==null))n.ResetResult();
                n.Container=name;n.ImageName=image;n.ContainerState=f[2];n.Detected=need;n.LastSync=when;
                n.ApplySite(url);
                next[next.IndexOf(item)]=n;
            }
        }
        if(rows.Count==0)throw new Exception("服务器未返回容器，已保留上次列表。");
        for(int i=0;i<next.Count;i++){
            var item=next[i];
            if(item.Id==source.Id){next[i]=item.Copy();next[i].LastSync=when;next[i].LastDockerRoute=route;}
            else if(item.Account&&item.SourceId==source.Id&&item.Container!=null&&!rows.Contains(item.Container)){
                next[i]=item.Copy();next[i].ContainerState="missing";next[i].ResetResult();next[i].ApplySite(null);
            }
        }
        Commit(next);return count;
    }
}

public partial class PortBook {
    async void SyncDocker(Entry nas){
        if(syncing||connecting){status.Text="正在连接服务器，请稍后再试。";return;}
        if(nas==null){status.Text="请在服务器详情启用 Docker。";return;}
        syncing=true;HidePassword();
        status.Text="正在读取服务器的 Docker 列表…";
        try{
            var route=await Task.Run(()=>NasRoute.Select(nas));
            string rows=await Task.Run(()=>CertdReport.ReadNas(route,true));
            if(!book.Items.Contains(nas)||OwnedWindows.Count>0){status.Text="记录正在编辑，请稍后再同步。";return;}
            int total=book.MergeDocker(nas,rows,route.UseTail()?"上次 · Tailscale":"上次 · 主地址");
            int sites=book.Items.Where(x=>x.Account&&x.SourceId==nas.Id&&x.ProxyUrl!=null).Select(x=>x.Container).Distinct().Count();
            filter=Accounts;chosen=book.Items.Where(x=>x.SourceId==nas.Id&&x.Account&&!x.Archived).Select(x=>x.Id).FirstOrDefault();search.Clear();
            Refresh();
            status.Text=NasRoute.Describe(route)+"  ·  已同步 "+total+" 个容器  ·  已匹配 "+sites+" 个反代入口";
        }catch(Exception ex){status.Text="同步失败，保留原有记录。"+ex.Message;}
        finally{syncing=false;}
    }
    static WrapPanel AccountTags(Entry e){
        var tags=new WrapPanel();
        Action<string,int> tag=(label,tone)=>{
            var badge=Box(T(label,11,tone==1?green:tone==2?amber:muted,true),tone==1?"#D5F2E9":tone==2?"#FCE8D8":"#E3EBF0",4,5);
            badge.Margin=Space(0,0,5,3);tags.Children.Add(badge);
        };
        tag(e.Requirement(),e.Requirement()=="待确认"?2:0);
        tag(PasswordState(e),!String.IsNullOrEmpty(e.Secret)?1:e.Requirement()=="需密码"?2:0);
        tag(e.ResultLabel(),e.ResultLabel()=="登录成功"?1:e.ResultLabel()=="登录失败"?2:0);
        if(e.ContainerState=="missing")tag("未找到容器",2);
        else if(e.ContainerState!=null&&e.ContainerState!="running")tag("未运行",2);
        return tags;
    }
}
