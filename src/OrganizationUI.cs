using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;

public partial class PortBook {
    readonly LocalOrganization organization;
    string groupFilter;
    string[] tagFilter=new string[0];
    bool HasLabels {get{return groupFilter!=null||tagFilter.Length!=0;}}
    static readonly string[] OrderNames={"默认排序","名称升序","名称降序","到期从近到远","到期从远到近","按分组","收藏优先"};
    static string GroupName(string name){return name==""?"未分组":name;}
    static bool SameLabel(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    void ApplyLabels(string group,string[] tags){
        groupFilter=group;tagFilter=tags;
        cards.ScrollToTop();Refresh();RevealSelection();
    }
    void ChangeOrder(AssetOrder order){
        organization.SetOrder(filter,order);
        cards.ScrollToTop();Refresh();RevealSelection();
    }
    ContextMenu SortMenu(Button owner){
        var menu=new ContextMenu{PlacementTarget=owner,Placement=PlacementMode.Bottom,FontFamily=FontFamily,FontSize=13,MinWidth=175};
        foreach(AssetOrder mode in Enum.GetValues(typeof(AssetOrder))){
            var option=mode;
            var item=new MenuItem{Header=OrderNames[(int)mode],IsChecked=organization.Order(filter)==mode,Padding=Space(9,6,9,6)};
            item.Click+=(s,a)=>{
                try{ChangeOrder(option);}
                catch(Exception){status.Text="未能保存排序，原设置已保留。";}
            };
            menu.Items.Add(item);
        }
        return menu;
    }
    void AddOrganizationTools(List<Entry> choices){
        var line=new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(115)});
        line.ColumnDefinitions.Add(new ColumnDefinition());
        var labels=Tile(Symbol("folder","筛选分组",HasLabels?green:ink,12),
            ()=>FilterDialog(choices).ShowDialog(),HasLabels?"#E3EEFF":"#F1F4FA",7);
        AutomationProperties.SetName(labels,"筛选分组与标签");
        labels.ToolTip="按分组和标签筛选当前目录";
        labels.Margin=Space(0,0,6);Add(line,labels);
        Button sort=null;
        string text=OrderNames[(int)organization.Order(filter)];
        sort=Tile(Symbol("sort",text,green,12),()=>SortMenu(sort).IsOpen=true,"#F1F4FA",7);
        sort.ToolTip="排序 · 按目录保存";AutomationProperties.SetName(sort,"排序 · "+text);
        Grid.SetColumn(sort,1);Add(line,sort);Add(summary,line);
        if(HasLabels){
            var terms=tagFilter.Select(x=>"#"+x);
            if(groupFilter!=null)terms=new[]{GroupName(groupFilter)}.Concat(terms);
            var description=Line(String.Join("  ·  ",terms),12,green,true);
            Add(summary,Pair(description,SummaryAction("移除",()=>ApplyLabels(null,new string[0]))),6);
        }
    }
    void ListLabels(Panel parent,Entry entry){
        var labels=organization.Get(entry);
        if(labels.Group==""&&labels.Tags.Length==0)return;
        string group=labels.Group.Length>0?labels.Group+"   ":"";
        Add(parent,Line(group+String.Join("  ",labels.Tags.Select(t=>"#"+t)),12,green),6);
    }
    void LabelRow(Panel parent,Entry e){
        var labels=organization.Get(e);
        var line=new WrapPanel();
        if(!e.Archived){
            var edit=Tile(Symbol("folder","设置分组与标签",green,12),()=>Organize(e),"#E3EEFF",7);
            edit.ToolTip="设置分组与标签   Ctrl + G";AutomationProperties.SetName(edit,"设置分组与标签");
            edit.Margin=Space(0,0,7,4);Add(line,edit);
        }
        Action<string,bool> chip=(name,group)=>{
            var b=B(group?name:"#"+name,()=>{
                if(group)ApplyLabels(SameLabel(groupFilter,name)?null:name,tagFilter);
                else ApplyLabels(groupFilter,ToggleLabel(tagFilter,name));
            },group?"#E7E9F8":"White",group?purple:muted);
            if(group?SameLabel(groupFilter,name):tagFilter.Any(t=>SameLabel(t,name))){
                b.Background=Paint("Fill");b.Foreground=Paint("White");
            }
            b.FontSize=12;b.Padding=Space(9,6,9,6);b.Margin=Space(0,0,6,4);
            b.ToolTip="在当前目录筛选或取消此"+(group?"分组":"标签");Add(line,b);
        };
        if(labels.Group.Length>0)chip(labels.Group,true);
        foreach(var tag in labels.Tags)chip(tag,false);
        if(line.Children.Count>0)Add(parent,line,10);
    }
    static string[] ToggleLabel(string[] values,string value){
        return values.Any(v=>SameLabel(v,value))?values.Where(v=>!SameLabel(v,value)).ToArray():values.Concat(new[]{value}).ToArray();
    }
    static Button LabelChoice(string text,bool selected,Action action){
        var b=B(text,action,selected?"#DDEBFF":"#F0F2F7",selected?green:ink);
        b.FontSize=13;b.Margin=Space(0,0,7,7);b.Padding=Space(12,7,12,7);
        AutomationProperties.SetItemStatus(b,selected?"已选中":"未选中");
        return b;
    }
    Window LabelDialog(string title,out StackPanel form,out StackPanel footer){
        HidePassword();
        var dialog=new Window{Title=title+" · PortBook",Width=Math.Min(565,SystemParameters.WorkArea.Width),
            Height=Math.Min(565,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Paint("Surface"),FontFamily=FontFamily,ShowInTaskbar=false,UseLayoutRounding=true,
            MinWidth=Math.Min(410,SystemParameters.WorkArea.Width),MinHeight=Math.Min(300,SystemParameters.WorkArea.Height)};
        if(IsVisible)dialog.Owner=this;
        var frame=new DockPanel{Margin=Space(24,20,24,17)};
        footer=Row();footer.Margin=Space(0,14);DockPanel.SetDock(footer,Dock.Bottom);Add(frame,footer);
        form=new StackPanel{Margin=Space(0,0,10,4)};Add(form,T(title,21,ink,true));
        Add(frame,Scroll(form));dialog.Content=frame;
        return dialog;
    }
    void Organize(Entry e){
        if(Available(e))OrganizationDialog(e).ShowDialog();
    }
    Window OrganizationDialog(Entry e){
        StackPanel form,footer;
        var dialog=LabelDialog("分组与标签",out form,out footer);
        Add(form,Line(e.Name+"   ·   "+LabelFor(e),13,muted),5);
        var choices=book.VisibleItems.Where(x=>!x.Archived).ToList();
        var current=organization.Get(e);
        var group=Option(form,"分组  ·  选择已有分组或输入新名称",current.Group);
        group.MaxLength=24;AutomationProperties.SetName(group,"分组");
        var groups=new WrapPanel();
        Action drawGroups=()=>{
            groups.Children.Clear();
            Add(groups,LabelChoice("未分组",group.Text.Trim()=="",()=>group.Clear()));
            foreach(var name in organization.Choices(choices,true)){
                var value=name;Add(groups,LabelChoice(name,SameLabel(group.Text.Trim(),name),()=>group.Text=value));
            }
        };
        group.TextChanged+=(s,a)=>drawGroups();drawGroups();Add(form,groups,9);
        var tags=Option(form,"标签  ·  用逗号分隔，最多 8 个",String.Join("，",current.Tags));
        AutomationProperties.SetName(tags,"标签");
        var options=new WrapPanel();
        var existing=organization.Choices(choices,false).ToList();
        Action drawTags=()=>{
            options.Children.Clear();
            var values=LocalOrganization.Tags(tags.Text);
            foreach(var name in existing.Concat(values).Distinct(StringComparer.OrdinalIgnoreCase)){
                var value=name;
                bool on=values.Any(v=>SameLabel(v,value));
                Add(options,LabelChoice((on?"✓  ":"")+value,on,()=>{
                    tags.Text=String.Join("，",ToggleLabel(values,value));tags.CaretIndex=tags.Text.Length;
                }));
            }
        };
        tags.TextChanged+=(s,a)=>drawTags();drawTags();Add(form,options,9);
        var tip=new StackPanel();
        Add(tip,T("例如，分组填「个人项目」，标签填「博客，生产环境」。",13,muted));
        Add(tip,T("清空相应输入框即可移除。分组和标签仅保存在本机，不随备份导出。",12,muted),5);
        Add(form,Box(tip,"#F2F6FC",13,10),12);
        var edits=new PendingEdits(dialog,group,tags);
        var save=B("保存设置",()=>{
            if(!Available(e))throw new InvalidOperationException("记录已变更，请重新打开。");
            organization.Assign(e,group.Text,tags.Text);
            Refresh();RevealSelection();
            status.Text=chosen==e.Id?"已保存分组与标签。":"已保存，记录不再符合当前筛选。";
            edits.Finish();
        },green,"White");
        EditorFooter(footer,save,dialog);dialog.Loaded+=(s,a)=>group.Focus();
        return dialog;
    }
    Window FilterDialog(List<Entry> entries){
        StackPanel form,footer;
        var dialog=LabelDialog("筛选分组与标签",out form,out footer);
        string group=groupFilter;var tags=tagFilter;
        Add(form,T("限定当前目录。选中多个标签时，只显示同时具备这些标签的资产。",13,muted),6);
        Add(form,Symbol("folder","分组  ·  单选",ink,15),22);
        var folders=new WrapPanel();Add(form,folders,12);
        Add(form,Symbol("tag","标签  ·  多选",ink,15),17);
        var chips=new WrapPanel();Add(form,chips,12);
        var groups=organization.Choices(entries,true).ToList();
        var labels=organization.Choices(entries,false).ToList();
        if(group!=null&&group.Length>0&&!groups.Contains(group,StringComparer.OrdinalIgnoreCase))groups.Add(group);
        foreach(var value in tags)if(!labels.Contains(value,StringComparer.OrdinalIgnoreCase))labels.Add(value);
        var count=T("",13,green,true);
        Action draw=null;
        draw=()=>{
            folders.Children.Clear();chips.Children.Clear();
            foreach(var name in new string[]{null,""}.Concat(groups)){
                string value=name;
                Add(folders,LabelChoice(name==null?"全部分组":GroupName(name),SameLabel(group,name),()=>{group=value;draw();}));
            }
            foreach(var name in labels){
                string value=name;
                bool on=tags.Any(t=>SameLabel(t,value));
                Add(chips,LabelChoice((on?"✓  ":"")+name,on,()=>{tags=ToggleLabel(tags,value);draw();}));
            }
            if(labels.Count==0)Add(chips,T("暂无标签。可在资产详情点击「设置分组与标签」添加。",13,muted));
            var words=search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            count.Text="符合全部条件的资产共 "+entries.Count(e=>organization.Includes(e,group,tags)&&
                InSlice(e,slice)&&words.All(w=>MatchesSearch(e,w)))+" 条";
        };
        draw();
        Add(form,Box(count,"#EFF5FE",13,10),20);
        Add(footer,B("重置",()=>{group=null;tags=new string[0];draw();},"White",green));
        var cancel=B("取消",dialog.Close);cancel.IsCancel=true;Add(footer,cancel);
        var apply=B("应用筛选",()=>{ApplyLabels(group,tags);dialog.Close();},green,"White");
        apply.IsDefault=true;apply.Margin=Space();Add(footer,apply);
        footer.HorizontalAlignment=HorizontalAlignment.Right;
        return dialog;
    }
    void GroupOverview(Panel parent,List<Entry> entries){
        var groups=entries.GroupBy(e=>organization.Get(e).Group,StringComparer.OrdinalIgnoreCase)
            .OrderBy(g=>g.Key.Length==0).ThenByDescending(g=>g.Count()).ThenBy(g=>g.Key).ToList();
        if(!groups.Any(g=>g.Key.Length>0))return;
        var pane=new StackPanel();
        Add(pane,TitleRow("资产分组","folder",SummaryAction("全部分组",()=>{
            Navigate(0);FilterDialog(entries).ShowDialog();
        })));
        foreach(var g in groups.Take(4)){
            string name=g.Key;
            var row=Pair(Line(GroupName(name),13,ink,true),T(g.Count()+" 条  ›",13,green,true));
            Add(pane,Tile(row,()=>{Navigate(0);ApplyLabels(name,new string[0]);},"#F3F6FC",10),8);
        }
        Add(parent,Box(pane),14);
    }
}
