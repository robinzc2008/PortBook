using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public partial class Entry {
    [ScriptIgnore] internal bool ApiWrapped;
    internal string ApiValue(){
        if(!Api||String.IsNullOrEmpty(Secret))throw new InvalidOperationException();
        return ApiWrapped?Book.Open(Convert.FromBase64String(Secret)):Secret;
    }
    internal void StoreApi(string value,bool protect){
        if(!Api)throw new InvalidOperationException();
        Secret=String.IsNullOrEmpty(value)?null:protect?Convert.ToBase64String(Book.Seal(value)):value;
        ApiWrapped=protect;
    }
}

public partial class Book {
    const string LedgerFormat="PortBook.API.DPAPI.1";
    sealed class ProtectedLedger {
        public string Format;
        public List<Entry> Rows;
    }
    internal bool ProtectedApi {get;private set;}
    void ReadLedger(string json){
        bool wrapped=json.TrimStart().StartsWith("{",StringComparison.Ordinal);
        List<Entry> rows;
        if(wrapped){
            var data=Json.Deserialize<ProtectedLedger>(json);
            if(data==null||data.Format!=LedgerFormat)throw new InvalidDataException();
            rows=data.Rows;
        }else rows=Json.Deserialize<List<Entry>>(json);
        if(rows==null||rows.Any(e=>e==null))throw new InvalidDataException();
        foreach(var e in rows)if(e.Api)e.ApiWrapped=wrapped;
        Items=rows;ProtectedApi=wrapped;
    }
    internal void SetApiProtection(bool protect){
        if(ProtectedApi==protect)return;
        // Convert copies, including archives. Publish the new state only after atomic replacement.
        var next=Items.ToList();
        for(int i=0;i<next.Count;i++){
            var entry=next[i];
            if(!entry.Api)continue;
            var copy=entry.Copy();
            if(!String.IsNullOrEmpty(entry.Secret)){
                var original=entry.ApiValue();
                copy.StoreApi(original,protect);
                if(!String.Equals(original,copy.ApiValue(),StringComparison.Ordinal))throw new InvalidDataException();
            }else copy.ApiWrapped=protect;
            next[i]=copy;
        }
        WriteLedger(next,protect);
    }
}
