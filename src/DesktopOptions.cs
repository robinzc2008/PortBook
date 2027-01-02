using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Web.Script.Serialization;
using Microsoft.Win32;

internal sealed class DesktopOptions {
    public bool KeepInTray,Reminders;
    public int Mode,Hue;
    public bool ReduceMotion,CompactHome;
    public bool IdleLock,SessionLock,VerifyView,VerifyCopy,PrivateClipboard;
    public int IdleMinutes=5,ClearSeconds=30;
    public static readonly int[] Delays={1,3,5,10,15,30,60},Durations={15,30,60,120};
    // The ledger format is authoritative even if desktop settings are reset.
    [ScriptIgnore] public bool ProtectApi;
    public int Days=7,Minutes=540;
    public string LastSent="";
    public string[] Dates=new string[0];
    public DesktopOptions Copy(){return (DesktopOptions)MemberwiseClone();}
    internal bool ReducesProtection(DesktopOptions next){
        return (IdleLock&&(!next.IdleLock||next.IdleMinutes>IdleMinutes))||
            (SessionLock&&!next.SessionLock)||(VerifyView&&!next.VerifyView)||(VerifyCopy&&!next.VerifyCopy)||
            (PrivateClipboard&&(!next.PrivateClipboard||next.ClearSeconds>ClearSeconds))||(ProtectApi&&!next.ProtectApi);
    }
    public static readonly int[] Horizons={1,3,7,14,30};
    public static string Day(DateTime value){return value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    public static bool Eligible(Entry e){
        return !e.Archived&&!e.Account&&!e.NoDue&&e.Days!=Int32.MaxValue;
    }
    public bool Matches(Entry e){return Eligible(e)&&e.Days>=0&&e.Days<=Days;}
    public bool Snapshot(Book book){
        var next=Reminders?book.VisibleItems.Where(Eligible).Select(e=>e.Due).OrderBy(x=>x,StringComparer.Ordinal).ToArray():new string[0];
        if(Dates.SequenceEqual(next))return false;
        Dates=next;return true;
    }
    public string Notice(DateTime now){
        if(!Reminders||now.TimeOfDay.TotalMinutes<Minutes||LastSent==Day(now))return null;
        string start=Day(now),end=Day(now.AddDays(Days));
        int total=Dates.Count(x=>String.CompareOrdinal(x,start)>=0&&String.CompareOrdinal(x,end)<=0);
        if(total==0)return null;
        return "未来 "+Days+" 天内有 "+total+" 项资产到期，含今天 "+Dates.Count(x=>x==start)+" 项。点击查看明细。";
    }
    public bool Valid(){
        DateTime day;
        return Delays.Contains(IdleMinutes)&&Durations.Contains(ClearSeconds)&&
            Horizons.Contains(Days)&&Minutes>=0&&Minutes<1440&&Dates!=null&&
            Dates.All(x=>DateTime.TryParseExact(x,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day));
    }
}

internal sealed class DesktopStore {
    readonly string file;
    public bool Unavailable {get;private set;}
    public DesktopOptions Current {get;private set;}
    public DesktopStore(string path){
        file=path+".desktop";
        Current=new DesktopOptions();
        if(!File.Exists(file))return;
        try{
            var data=new JavaScriptSerializer().Deserialize<DesktopOptions>(Book.Open(File.ReadAllBytes(file)));
            if(data==null||!data.Valid())throw new InvalidDataException();
            Current=data;
        }catch(Exception){Unavailable=true;}
    }
    public void Store(DesktopOptions value){
        if(Unavailable||!value.Valid())throw new InvalidDataException("本机桌面设置不可用，已保留原文件。");
        byte[] bytes=Book.Seal(new JavaScriptSerializer().Serialize(value));
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var tmp=file+".new";
        File.WriteAllBytes(tmp,bytes);
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        Current=value;
    }
    public void UpdateDates(Book book){
        var value=Current.Copy();
        if(value.Snapshot(book))Store(value);
    }
    public bool Notify(DateTime now,Action<string> send){
        var note=Current.Notice(now);
        if(note==null)return false;
        send(note);
        var next=Current.Copy();next.LastSent=DesktopOptions.Day(now);
        try{Store(next);}catch{Current=next;throw;}
        return true;
    }
}

internal static class StartupOption {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run",Name="PortBookCommunity";
    internal static string Command(string exe){return "\""+exe+"\" --tray";}
    internal static string Read(){
        using(var key=Registry.CurrentUser.OpenSubKey(Key)){
            if(key==null)return null;
            var value=key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(value!=null&&key.GetValueKind(Name)!=RegistryValueKind.String)
                throw new InvalidOperationException("登录启动项由其他程序管理。");
            return (string)value;
        }
    }
    internal static void Change(string expected,string next){
        if(expected==next)return;
        if(Read()!=expected)throw new InvalidOperationException("启动项已改变，请重新打开设置。");
        using(var key=Registry.CurrentUser.CreateSubKey(Key)){
            if(next==null)key.DeleteValue(Name,false);
            else key.SetValue(Name,next,RegistryValueKind.String);
        }
    }
}
