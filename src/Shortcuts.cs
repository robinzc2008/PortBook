using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Diagnostics;

internal sealed class LocalShortcuts {
    const int Limit=12;
    readonly string file;
    List<string> stars=new List<string>(), recent=new List<string>();
    public bool Unavailable {get;private set;}
    public LocalShortcuts(string path){
        file=path+".shortcuts";
        if(!File.Exists(file))return;
        try{
            string json=Book.Open(File.ReadAllBytes(file));
            var ids=new JavaScriptSerializer().Deserialize<string[][]>(json);
            if(ids==null||ids.Length!=2||ids.Any(a=>a==null||a.Any(String.IsNullOrEmpty)))
                throw new InvalidDataException();
            stars=ids[0].Distinct().ToList();
            recent=ids[1].Distinct().Take(Limit).ToList();
        }catch(Exception){Unavailable=true;}
    }
    public bool Starred(string id){return stars.Contains(id);}
    public bool HasHistory {get{return recent.Count>0;}}
    public List<Entry> Resolve(Book book,bool favorites){
        var lookup=book.VisibleItems.Where(e=>!e.Archived).ToLookup(e=>e.Id);
        return (favorites?stars:recent).Select(id=>lookup[id].FirstOrDefault()).Where(e=>e!=null).ToList();
    }
    public bool Toggle(string id){
        var next=stars.ToList();
        if(!next.Remove(id))next.Insert(0,id);
        return Store(next,recent);
    }
    public bool Visit(string id){
        if(recent.Count>0&&recent[0]==id)return true;
        var next=recent.ToList();next.Remove(id);next.Insert(0,id);
        return Store(stars,next.Take(Limit).ToList());
    }
    public bool Clear(){return Store(stars,new List<string>());}
    bool Store(List<string> favorites,List<string> history){
        if(Unavailable)return false;
        try{
            var bytes=Book.Seal(new JavaScriptSerializer().Serialize(new[]{favorites,history}));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var tmp=file+".new";
            File.WriteAllBytes(tmp,bytes);
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            stars=favorites;recent=history;
            return true;
        }catch(Exception){return false;}
    }
}

public partial class PortBook {
    readonly LocalShortcuts shortcuts;
    bool recentTab;
    bool ShortcutView {get{return filter==Favorites||filter==Recent;}}
    const string ShortcutError="收藏和访问记录无法保存，请检查本机数据目录。资产账簿仍可使用。";
    static int Category(Entry e){return e.Server?1:e.Api?3:e.Account?Accounts:2;}
    bool Available(Entry e){return e!=null&&!e.Archived&&book.VisibleItems.Contains(e);}
    void Visit(Entry e){
        if(Available(e)&&!shortcuts.Visit(e.Id))status.Text=ShortcutError;
    }
    void SelectEntry(Entry e){
        Visit(e);
        chosen=e.Id;Refresh();RevealSelection();
    }
    void OpenEntry(Entry e){
        if(!Available(e))return;
        Visit(e);
        Navigate(Category(e),e.Id);
    }
    void StarEntry(Entry e){
        if(!Available(e))return;
        if(!shortcuts.Toggle(e.Id)){status.Text=ShortcutError;return;}
        bool added=shortcuts.Starred(e.Id);
        if(added)recentTab=false;
        Refresh();RevealSelection();
        status.Text=added?"已加入收藏，可在首页快速打开。":"已取消收藏，原记录仍然保留。";
    }
    Button StarButton(Entry e){
        bool on=shortcuts.Starred(e.Id);
        var button=Tile(OverviewIcon(on?"starred":"star",on?"#AC6400":"#626979",17),
            ()=>StarEntry(e),on?"#FFF1CA":"White",9);
        button.ToolTip=(on?"取消收藏":"加入收藏")+"   Ctrl + D";
        AutomationProperties.SetName(button,on?"取消收藏":"加入收藏");
        button.Margin=Space(0,0,8);return button;
    }
    void ClearRecent(){
        if(!Confirm("清空这台电脑的最近访问记录？收藏和资产将保留。"))return;
        if(!shortcuts.Clear()){status.Text=ShortcutError;return;}
        Refresh();status.Text="已清空最近访问。";
    }
    void OpenSsh(Entry e){
        if(!Available(e)||e.Hold)return;
        Book.Arguments(e);
        if(NasRoute.Automatic(e))NasAction(e,Login);else Login(e);
    }
    Button QuickAction(Entry e){
        Uri url;
        Action run;string icon,label;
        if(e.Server&&!e.Hold&&!String.IsNullOrEmpty(e.Key)&&!String.IsNullOrEmpty(e.Hosts)){
            icon="terminal";label="打开 SSH";run=()=>OpenSsh(e);
        }else if(e.Account&&LoginAddress(e.Host,out url)){
            icon="external";label="打开网站";
            run=()=>Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});
        }else if(e.Server&&e.OfficialSite()!=null){
            icon="external";label="打开官网";
            run=()=>Process.Start(new ProcessStartInfo(e.OfficialSite()){UseShellExecute=true});
        }else if(e.Kind=="证书"&&Book.ValidHost(e.Host)){
            icon="shield";label="检查网站 HTTPS";run=()=>Query(e);
        }else{
            icon="arrow";label="查看详情";run=null;
        }
        var button=Tile(OverviewIcon(icon,green,15),()=>{
            if(!Available(e))return;
            OpenEntry(e);
            if(run!=null)run();
        },"#E7EFFD",8);
        button.ToolTip=label;AutomationProperties.SetName(button,e.Name+" · "+label);
        button.VerticalAlignment=VerticalAlignment.Center;
        return button;
    }
    FrameworkElement ShortcutCard(Entry e){
        var info=new StackPanel();
        Add(info,Line(e.Name,14,ink,true));
        Add(info,Line(e.Account?"账号密码":e.Server?"服务器":e.Api?"AI 与 API":"证书",12,muted),3);
        var line=new DockPanel();Add(line,KindBadge(e));Add(line,info);
        var open=Tile(line,()=>OpenEntry(e),"Transparent",4);
        open.ToolTip="查看详情 · "+e.Name;AutomationProperties.SetName(open,"查看 "+e.Name);
        return Box(Pair(open,QuickAction(e)),"#F5F7FC",8,12);
    }
    void AddShelf(){
        var pane=new StackPanel();
        var favorites=shortcuts.Resolve(book,true);
        var history=shortcuts.Resolve(book,false);
        if(favorites.Count==0&&history.Count>0)recentTab=true;
        if(history.Count==0&&favorites.Count>0)recentTab=false;
        Action draw=null;
        draw=()=>{
            pane.Children.Clear();
            var options=Row();
            foreach(bool isHistory in new[]{false,true}){
                bool recent=isHistory;
                bool active=recent==recentTab;
                string title=recent?"最近访问":"我的收藏";
                var tab=Tile(Symbol(recent?"clock":"star",title,active?ink:muted,13),
                    ()=>{recentTab=recent;draw();Appearance.Enter(pane);},active?"White":"Transparent");
                tab.Padding=Space(12,5,12,5);
                AutomationProperties.SetName(tab,title);
                if(active)AutomationProperties.SetItemStatus(tab,"已选中");
                Add(options,tab);
            }
            var tabs=Box(options,"#EBEEF4",3,10);tabs.HorizontalAlignment=HorizontalAlignment.Left;
            var more=SummaryAction("查看全部  ›",()=>Navigate(recentTab?Recent:Favorites));
            more.Background=Paint("Surface");more.Foreground=Paint(green);
            Add(pane,Pair(tabs,more));
            var items=recentTab?history:favorites;
            if(shortcuts.Unavailable)Add(pane,T("无法读取本机快捷记录。原文件已保留。",13,amber),12);
            else if(items.Count==0)Add(pane,T(recentTab?"主动打开的资产会显示在这里，最多保留 12 条。":
                "在资产详情点击星标，或按 Ctrl + D，把常用资产放在这里。",13,muted),12);
            else{
                var slots=new UniformGrid{Columns=3};
                foreach(var e in items.Take(3)){
                    var item=ShortcutCard(e);
                    int i=slots.Children.Count;item.Margin=Space(i==0?0:5,0,i==2?0:5);
                    Add(slots,item);
                }
                Add(pane,slots,12);
            }
        };
        draw();Add(view,Box(pane,"White",15,16),14);
    }
}
