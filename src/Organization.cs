using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal enum AssetOrder { Default, Name, ReverseName, Due, ReverseDue, Group, Stars }

internal sealed class LocalOrganization {
    public sealed class Labels {
        public string Group="";
        public string[] Tags=new string[0];
    }
    public sealed class State {
        public int Version=1;
        public Dictionary<string,Labels> Rows=new Dictionary<string,Labels>();
        public Dictionary<string,AssetOrder> Orders=new Dictionary<string,AssetOrder>();
    }
    public const int MaxTags=8;
    static readonly StringComparer Same=StringComparer.OrdinalIgnoreCase;
    static readonly char[] Delimiters={',','，',';','；','、'};
    readonly string file;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    State data=new State();
    public bool Unavailable {get;private set;}
    public LocalOrganization(string path){
        file=path+".organization";
        if(!File.Exists(file))return;
        try{
            var saved=json.Deserialize<State>(Book.Open(File.ReadAllBytes(file)));
            if(saved==null||saved.Version!=1||saved.Rows==null||saved.Orders==null||
               saved.Orders.Values.Any(v=>!Enum.IsDefined(typeof(AssetOrder),v))||
               saved.Rows.Any(p=>String.IsNullOrEmpty(p.Key)||p.Value==null||p.Value.Group==null||
               p.Value.Tags==null||p.Value.Tags.Length>MaxTags||p.Value.Tags.Any(String.IsNullOrWhiteSpace)))
                throw new InvalidDataException();
            data=saved;
        }catch(Exception){Unavailable=true;}
    }
    static readonly Labels Empty=new Labels();
    public Labels Get(Entry e){
        Labels labels;
        return e!=null&&e.Id!=null&&data.Rows.TryGetValue(e.Id,out labels)?labels:Empty;
    }
    public AssetOrder Order(int category){
        AssetOrder order;
        return data.Orders.TryGetValue(category.ToString(),out order)?order:AssetOrder.Default;
    }
    public static string[] Tags(string input){
        return (input??"").Split(Delimiters).Select(t=>t.Trim()).Where(t=>t.Length>0).Distinct(Same).ToArray();
    }
    public IEnumerable<string> Choices(IEnumerable<Entry> entries,bool groups){
        var values=entries.Select(Get);
        return (groups?values.Select(x=>x.Group):values.SelectMany(x=>x.Tags))
            .Where(v=>v.Length>0).Distinct(Same).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase);
    }
    public void Assign(Entry e,string group,string text){
        group=(group??"").Trim();
        string[] tags=Tags(text);
        if(group=="未分组"||group=="全部分组")
            throw new ArgumentException("这个名称已用于筛选。要移出分组，请留空分组名称。");
        if(group.Length>24||group.Any(Char.IsControl)||group.IndexOfAny(Delimiters)>=0)
            throw new ArgumentException("每项资产只能填一个分组，最多 24 个字符，不含分隔符。");
        if(tags.Length>MaxTags||tags.Any(t=>t.Length>20||t.Any(Char.IsControl)))
            throw new ArgumentException("最多添加 8 个标签，每个不超过 20 个字符。");
        var rows=new Dictionary<string,Labels>(data.Rows);
        if(group.Length==0&&tags.Length==0)rows.Remove(e.Id);
        else rows[e.Id]=new Labels{Group=group,Tags=tags};
        Store(new State{Rows=rows,Orders=data.Orders});
    }
    public void SetOrder(int category,AssetOrder order){
        if(Order(category)==order)return;
        var orders=new Dictionary<string,AssetOrder>(data.Orders);
        if(order==AssetOrder.Default)orders.Remove(category.ToString());
        else orders[category.ToString()]=order;
        Store(new State{Rows=data.Rows,Orders=orders});
    }
    void Store(State next){
        if(Unavailable)throw new InvalidDataException("分组文件无法读取，已保留原文件。");
        var bytes=Book.Seal(json.Serialize(next));
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var temp=file+".new";
        File.WriteAllBytes(temp,bytes);
        if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        data=next;
    }
    public bool Includes(Entry entry,string group,string[] tags){
        var labels=Get(entry);
        return (group==null||Same.Equals(group,labels.Group))&&tags.All(t=>labels.Tags.Contains(t,Same));
    }
    public bool Search(Entry entry,string term){
        var labels=Get(entry);
        return labels.Group.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||
            labels.Tags.Any(t=>t.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
    }
    public IEnumerable<Entry> Sorted(IEnumerable<Entry> entries,int category,bool dueFirst,LocalShortcuts shortcuts){
        var names=StringComparer.CurrentCultureIgnoreCase;
        switch(Order(category)){
            case AssetOrder.Name:return entries.OrderBy(e=>e.Name,names);
            case AssetOrder.ReverseName:return entries.OrderByDescending(e=>e.Name,names);
            case AssetOrder.Due:return entries.OrderBy(e=>e.Days);
            case AssetOrder.ReverseDue:return entries.OrderBy(e=>e.Days==int.MaxValue).ThenByDescending(e=>e.Days);
            case AssetOrder.Group:return entries.OrderBy(e=>Get(e).Group.Length==0).ThenBy(e=>Get(e).Group,names).ThenBy(e=>e.Name,names);
            case AssetOrder.Stars:return entries.OrderByDescending(e=>shortcuts.Starred(e.Id));
            default:return dueFirst?entries.OrderBy(e=>e.Days):entries;
        }
    }
}
