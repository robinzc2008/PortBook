using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

public partial class PortBook {
    static FrameworkElement WelcomeArt(){
        var stack=new Grid{Width=160,Height=102,Margin=Space(12,0,8)};
        for(int i=0;i<3;i++){
            var sheet=new Grid{Width=123,Height=75,RenderTransformOrigin=new Point(.5,.5)};
            sheet.RenderTransform=new RotateTransform((i-1)*15-4);
            sheet.Margin=Space(14*i,10*(2-i),14*(2-i),10*i);
            Add(sheet,new Border{Background=Paint(i==2?"#FFFFFF":"#55FFFFFF"),CornerRadius=new CornerRadius(11)});
            if(i==2){
                var body=new DockPanel{Margin=new Thickness(13)};
                var mark=Box(OverviewIcon("layers","White",16),"Fill",7,8);
                mark.VerticalAlignment=VerticalAlignment.Top;Add(body,mark);
                var lines=new StackPanel{Margin=Space(10,2)};
                foreach(int w in new[]{51,35,43})
                    Add(lines,new Border{Height=5,Width=w,Background=Paint("Fill"),Opacity=w==51?1:.35,
                        HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(3)},w==51?0:7);
                Add(body,lines);Add(sheet,body);
            }
            Add(stack,sheet);
        }
        return stack;
    }
    static string CreationHint(int category){
        switch(category){
            case 1:return "记录地址、续费和用途，SSH 可稍后配置。";
            case Accounts:return "保存网站或应用的登录资料。";
            case 3:return "登记接口地址、密钥和有效期。";
            default:return "填写具体域名，按需检查 HTTPS。";
        }
    }
    Button CreationChoice(int category,Action<int> select){
        var kind=new Entry{Kind=filters[category]};
        string name=category==3?"AI 与 API":kind.Kind;
        var icon=Box(OverviewIcon(KindIcon(kind),KindColor(kind),19),KindTint(kind),10,11);
        icon.VerticalAlignment=VerticalAlignment.Center;icon.Margin=Space(0,0,13);
        var title=new StackPanel();
        Add(title,T(name,15,ink,true));Add(title,T(CreationHint(category),12,muted),4);
        var row=new DockPanel();Add(row,icon);Add(row,Pair(title,T("›",21,muted)));
        var button=Tile(row,()=>select(category),"White",16);
        button.Tag=category;button.Margin=new Thickness(5);button.MinHeight=84;
        AutomationProperties.SetName(button,"新增"+name);
        AutomationProperties.SetHelpText(button,CreationHint(category));
        return button;
    }
    FrameworkElement CreationChoices(Action<int> select){
        var layout=new UniformGrid{Columns=2,Margin=new Thickness(-5)};
        foreach(var category in new[]{1,Accounts,3})Add(layout,CreationChoice(category,select));
        if(book.CertificatesEnabled)Add(layout,CreationChoice(2,select));
        else{
            var copy=new StackPanel();
            Add(copy,Symbol("shield","网站证书已隐藏",muted,14));
            Add(copy,T("在左下角勾选「显示网站证书」后即可添加。",12,muted),6);
            var hint=Box(copy,"Soft",16,10);hint.Margin=new Thickness(5);Add(layout,hint);
        }
        return layout;
    }
    void CreateKind(int category){
        HidePassword();
        if(category==Accounts)EditAccount(null);
        else if(category==1||category==3||(category==2&&book.CertificatesEnabled))
            Edit(null,false,filters[category]);
    }
    bool TypedDirectory {get{return filter==1||filter==Accounts||filter==2||filter==3;}}
    void NewRecord(){
        HidePassword();
        if(TypedDirectory){CreateKind(filter);return;}
        var picker=new Window{Title="新增资产 · PortBook",Owner=this,ShowInTaskbar=false,
            Width=Math.Min(690,SystemParameters.WorkArea.Width),Height=Math.Min(398,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            Background=Paint(pale),FontFamily=FontFamily,UseLayoutRounding=true};
        int selected=-1;
        var content=new StackPanel{Margin=new Thickness(23,19,23,17)};
        Add(content,Pair(T("要添加哪类资产？",21,ink,true),T("Esc  取消",12,muted)));
        var choices=(UniformGrid)CreationChoices(category=>{selected=category;picker.Close();});
        Add(content,choices,16);
        picker.Loaded+=(s,a)=>choices.Children[0].Focus();
        var cancel=B("取消",picker.Close);cancel.HorizontalAlignment=HorizontalAlignment.Right;
        Add(content,cancel,15);
        picker.Content=Scroll(content);
        picker.KeyDown+=(s,a)=>{if(a.Key==Key.Escape){a.Handled=true;picker.Close();}};
        picker.ShowDialog();
        if(selected>=0&&IsVisible)CreateKind(selected);
    }
    void EmptyDirectory(){
        var body=new StackPanel();
        bool queue=filter==4||filter==5;
        string title=filter==4?"目前没有待处理事项":filter==5?"还没有归档记录":
            TypedDirectory?"还没有"+(filter==3?" API ":filters[filter])+"记录":"还没有可见的资产";
        Add(body,T(title,19,ink,true));
        string hint=filter==4?"有资产临近到期、缺少日期或需要核对时，会显示在这里。":
            filter==5?"在详情页底部选择「归档」，以后可以在这里恢复。":
            TypedDirectory?CreationHint(filter):"添加第一条资产，或在概览中查看已有记录的显示方式。";
        Add(body,T(hint,13,muted),8);
        var action=B(queue?"返回资产概览":"新增资产",()=>{if(queue)Navigate(Home);else NewRecord();},green,"White");
        action.HorizontalAlignment=HorizontalAlignment.Left;Add(body,action,17);
        Add(view,Box(body,"White",24,16),16);
    }
}
