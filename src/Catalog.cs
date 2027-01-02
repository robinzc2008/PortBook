using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

public partial class PortBook {
    readonly StackPanel summary=new StackPanel();
    ScrollViewer cards;
    bool navigating;
    string sourceId;
    Action returnToServer;
    enum Slice { All, Soon, Expired, Unknown, Saved, Missing, Held, CertWarning, Reminder }
    Slice slice;
    bool HasCriteria{get{return sourceId!=null||slice!=Slice.All||HasLabels||!String.IsNullOrWhiteSpace(search.Text);}}
    static string Caption(Slice value){
        switch(value){
            case Slice.Soon:return "30 天内到期";
            case Slice.Expired:return "已过期";
            case Slice.Unknown:return "待补日期";
            case Slice.Saved:return "已存密码";
            case Slice.Missing:return "待补密码";
            case Slice.Held:return "主机待核验";
            case Slice.CertWarning:return "CertD 异常";
            case Slice.Reminder:return "到期提醒";
            default:return "全部账号";
        }
    }
    bool InSlice(Entry e,Slice part){
        if(part==Slice.Reminder)return DesktopOptions.Eligible(e)&&e.Days>=0&&e.Days<=(desktop==null?7:desktop.Horizon);
        if(part==Slice.All)return true;
        if(e.Archived)return false;
        if(part==Slice.Held)return e.Server&&e.Hold;
        if(part==Slice.CertWarning)return e.Linked&&e.Certd!=null&&e.Certd.Warning();
        if(part==Slice.Saved)return e.Account&&!String.IsNullOrEmpty(e.Secret);
        if(part==Slice.Missing)return e.Account&&e.Requirement()=="需密码"&&String.IsNullOrEmpty(e.Secret);
        if(e.Account||e.NoDue)return false;
        int days=e.Days;
        return part==Slice.Soon?days>=0&&days<=30:part==Slice.Expired?days<0:days==int.MaxValue;
    }
    void Navigate(int category,string id=null,string source=null,Slice condition=Slice.All){
        renewed=priorBilling=null;
        returnToServer=null;
        groupFilter=null;tagFilter=new string[0];
        filter=category;chosen=id;sourceId=source;slice=condition;
        navigating=true;
        try{search.Clear();homeSearch.Clear();homeRows.Clear();homeMatches.Clear();}finally{navigating=false;}
        cards.ScrollToTop();Refresh();RevealSelection();
        Appearance.Enter(view);
    }
    void OpenRelated(Entry server,int category){
        int previous=filter;
        string words=search.Text;
        var group=groupFilter;var tags=tagFilter;
        var part=slice;
        Navigate(category,null,server.Id);
        returnToServer=()=>{
            if(!Matches(server,previous)||!InSlice(server,part)){
                Navigate(1,server.Id);
                return;
            }
            returnToServer=null;
            filter=previous;chosen=server.Id;sourceId=null;slice=part;
            groupFilter=group;tagFilter=tags;
            navigating=true;
            try{search.Text=words;}finally{navigating=false;}
            cards.ScrollToTop();Refresh();RevealSelection();
        };
    }
    void SelectSlice(Slice next){
        slice=next==slice?Slice.All:next;
        cards.ScrollToTop();Refresh();RevealSelection();
    }
    void RelatedRecords(Entry server){
        var linked=book.VisibleItems.Where(e=>!e.Archived&&e.SourceId==server.Id).ToList();
        int accounts=linked.Count(e=>e.Account),certs=linked.Count(e=>e.Linked);
        if(accounts+certs==0)return;
        var row=new WrapPanel();
        if(accounts>0)Add(row,B("关联账号  "+accounts+"  →",()=>OpenRelated(server,Accounts),"#DDF4EB",green));
        if(certs>0)Add(row,B("关联证书  "+certs+"  →",()=>OpenRelated(server,2),"#DDF4EB",green));
        Add(view,row,11);
    }
    Button SummaryAction(string label,Action action){
        var b=B(label,action,"#E7EEF2",ink);
        b.Padding=Space(8,5,8,5);b.Margin=new Thickness(0);
        return b;
    }
    void ShowSummary(int count,List<Entry> choices){
        summary.Children.Clear();
        AddOrganizationTools(choices);
        var label=T((filter==3?"AI 与 API":filters[filter])+"  ·  "+count+" 条",12,muted,true);
        if(HasCriteria)Add(summary,Pair(label,SummaryAction("清除筛选",()=>Navigate(filter))),7);
        else Add(summary,label,7);
        if(filter==Recent&&shortcuts.HasHistory)Add(summary,SummaryAction("清空最近访问",ClearRecent),8);
        if(sourceId!=null){
            var server=book.Items.FirstOrDefault(x=>x.Server&&x.Id==sourceId);
            if(server!=null){
                var source=T(ServerLabel(server),13,green,true);
                source.ToolTip=server.Host;
                Add(summary,Pair(source,SummaryAction("返回服务器",()=>{
                    if(returnToServer!=null)returnToServer();else Navigate(1,server.Id);
                })),6);
            }
        }
        if(slice!=Slice.All){
            var title=slice==Slice.Reminder?(desktop==null?7:desktop.Horizon)+" 天内到期":Caption(slice);
            Add(summary,Pair(T(title,12,green,true),SummaryAction("取消条件",()=>SelectSlice(Slice.All))),6);
        }
    }
    string ServerLabel(Entry server){
        return book.Items.Any(x=>x.Server&&x.Name==server.Name&&x.Id!=server.Id)
            ?server.Name+" · "+server.User+"@"+Book.Address(server):server.Name;
    }
    List<Entry> BuildCatalog(){
        var words=search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var entries=ShortcutView?shortcuts.Resolve(book,filter==Favorites):book.VisibleItems.Where(x=>Matches(x,filter));
        var choices=entries.Where(x=>sourceId==null||x.SourceId==sourceId).ToList();
        var scope=choices.Where(x=>organization.Includes(x,groupFilter,tagFilter)
            &&words.All(w=>MatchesSearch(x,w))).ToList();
        if(filter!=5&&!ShortcutView){
            var parts=filter==Accounts?new[]{Slice.All,Slice.Saved,Slice.Missing}:new[]{Slice.Soon,Slice.Expired,Slice.Unknown};
            var totals=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
            foreach(var part in parts){
                var which=part;
                int n=scope.Count(e=>InSlice(e,which));
                bool selected=which==slice;
                bool warning=n>0&&(which==Slice.Soon||which==Slice.Expired||which==Slice.Missing);
                var value=T(n.ToString("00"),20,warning?amber:green,true);
                var content=Pair(T(Caption(which),12,selected?green:muted,true),value);
                var quick=B(content,()=>SelectSlice(which),selected?"#DFECFF":"White");
                quick.ToolTip=selected&&which!=Slice.All?"再次点击取消此条件":"在当前结果中查看"+Caption(which);
                quick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                quick.Padding=new Thickness(10,12,10,12);
                quick.Margin=Space(0,0,which==parts.Last()?0:8);
                Add(totals,quick);
            }
            Add(view,totals);
        }
        var result=scope.Where(e=>InSlice(e,slice));
        var shown=organization.Sorted(result,filter,slice==Slice.Soon||slice==Slice.Expired||slice==Slice.Reminder||filter==4,shortcuts).ToList();
        ShowSummary(shown.Count,choices);
        return shown;
    }
}
