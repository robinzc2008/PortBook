using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;

internal sealed class RestorePlan {
    readonly List<Entry> original;
    internal readonly List<Entry> Pending=new List<Entry>();
    internal int Existing,Blocked;
    internal int Total{get{return Pending.Count+Existing+Blocked;}}
    internal static bool SameEndpoint(Entry a,Entry b){
        return a.Server&&b.Server&&a.Port==b.Port&&a.User==b.User&&
            String.Equals(a.Host,b.Host,StringComparison.OrdinalIgnoreCase);
    }
    internal RestorePlan(Book book,List<Entry> imported){
        original=book.Items;
        if(imported==null||imported.Any(e=>e==null||String.IsNullOrWhiteSpace(e.Id))||
            imported.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()!=imported.Count)
            throw new InvalidDataException("备份中的编号缺失或重复。");
        var local=original.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        var incoming=imported.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        var blockedSources=new HashSet<string>();
        foreach(var server in imported.Where(e=>e.Server)){
            Entry match;
            if(local.TryGetValue(server.Id,out match)&&!SameEndpoint(server,match))
                blockedSources.Add(server.Id);
        }
        foreach(var item in imported){
            if(!String.IsNullOrEmpty(item.SourceId)){
                Entry owner;
                if(!incoming.TryGetValue(item.SourceId,out owner)||!owner.Server||
                   !(item.Account||item.Linked))throw new InvalidDataException();
            }
            if(blockedSources.Contains(item.Id)||blockedSources.Contains(item.SourceId)){
                Blocked++;continue;
            }
            if(local.ContainsKey(item.Id)){Existing++;continue;}
            Pending.Add(item);
        }
    }
    internal bool Current(Book book){return Object.ReferenceEquals(original,book.Items);}
}

public partial class Book {
    internal void ApplyRestore(RestorePlan plan){
        if(!plan.Current(this)||plan.Pending.Count==0)throw new InvalidOperationException();
        Commit(Items.Concat(plan.Pending).ToList());
    }
}
