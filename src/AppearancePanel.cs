using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

public partial class PortBook {
    internal sealed partial class DesktopPanel {
        internal int mode,hue;
        internal CheckBox reduce;
        readonly StackPanel appearance=new StackPanel();
        readonly UniformGrid modes=new UniformGrid{Columns=3},colors=new UniformGrid{Columns=5};
        readonly ScrollViewer page=Scroll(null);
        Button appearanceTab,desktopTab;
        StackPanel desktopPage;
        readonly TextBlock description=T("",12,muted);
        internal void Tab(bool visual){
            if(appearanceTab==null)return;
            page.Content=visual?appearance:desktopPage;
            page.ScrollToTop();
            foreach(var item in new[]{appearanceTab,desktopTab}){
                bool selected=(item==appearanceTab)==visual;
                item.Background=Paint(selected?"Surface":"Transparent");
                item.Foreground=Paint(selected?green:muted);
                item.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                AutomationProperties.SetItemStatus(item,selected?"当前页面":"");
            }
            Appearance.Enter(page);
        }
        void BuildTabs(StackPanel form,DesktopOptions value){
            desktopPage=form;
            var tabs=new UniformGrid{Columns=2};
            appearanceTab=B("外观",()=>Tab(true));
            desktopTab=B("启动与提醒",()=>Tab(false));
            foreach(var item in new[]{appearanceTab,desktopTab}){
                item.Margin=Space();item.Padding=Space(9,7,9,7);Add(tabs,item);
            }
            var bar=Box(tabs,"#EBEEF4",3,11);bar.Margin=Space(0,0,0,13);
            DockPanel.SetDock(bar,Dock.Top);Add(Root,bar);Add(Root,page);
            mode=value.Mode>=0&&value.Mode<Appearance.Modes.Length?value.Mode:0;
            hue=value.Hue>=0&&value.Hue<Appearance.Names.Length?value.Hue:0;
            var pane=new StackPanel();
            Add(pane,Symbol("palette","外观模式",ink,15));
            Add(pane,modes,12);
            Add(pane,description,10);
            Add(appearance,Box(pane,"White",16,14));
            var palette=new StackPanel();
            Add(palette,Pair(Symbol("grid","强调色",ink,15),T("用于按钮、选中项和概览",12,muted)));
            Add(palette,colors,10);
            Add(appearance,Box(palette,"White",16,14),12);
            var motion=new StackPanel();
            reduce=Switch("减少动态效果",value.ReduceMotion,true);
            reduce.Checked+=(s,a)=>PreviewStyle();reduce.Unchecked+=(s,a)=>PreviewStyle();
            Add(motion,reduce);
            Add(motion,Note("关闭页面切换的淡入效果。系统停用动画时，应用也会自动停用。"),6);
            Add(appearance,Box(motion,"White",16,14),12);
            var reset=B("恢复默认外观",()=>{
                mode=0;hue=0;reduce.IsChecked=false;PreviewStyle();
            },"Transparent",green);reset.Margin=Space();reset.Padding=Space(6,5,6,5);
            Add(appearance,Pair(Note("即时预览 · 取消或关闭可恢复原设置"),reset),9);
            DrawStyle();
            Tab(true);
        }
        FrameworkElement Sample(bool dark){
            var panel=new DockPanel();
            string background=dark?"#1C2130":"#E7EDF8";
            string card=dark?"#343D50":"#FFFFFF";
            var side=new StackPanel{Width=28,Margin=Space(4,5,4,3)};
            for(int i=0;i<4;i++)Add(side,new Border{Height=i==0?8:4,CornerRadius=new CornerRadius(2),
                Background=i==0?Paint("Fill"):Solid(dark?"#5F6C85":"#AFBCD2")},i==0?0:5);
            Add(panel,side);
            var content=new Grid{Margin=Space(2,5,5,5)};
            content.RowDefinitions.Add(new RowDefinition{Height=new GridLength(15)});
            content.RowDefinitions.Add(new RowDefinition());
            var header=new Grid();header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition());
            var chip=new Border{Background=Paint("Fill"),CornerRadius=new CornerRadius(3),Margin=Space(0,0,2)};
            Add(header,chip);
            var tile=new Border{Background=Solid(card),CornerRadius=new CornerRadius(3),Margin=Space(2)};
            Grid.SetColumn(tile,1);Add(header,tile);Add(content,header);
            var rows=new StackPanel{Margin=Space(6,4,6,3)};
            foreach(int width in new[]{22,32,18})Add(rows,new Border{Width=width,Height=3,CornerRadius=new CornerRadius(1),
                HorizontalAlignment=HorizontalAlignment.Left,Background=Solid(dark?"#8897AD":"#BAC9E1")},2);
            var canvas=new Border{Child=rows,Background=Solid(card),CornerRadius=new CornerRadius(4),Margin=Space(0,4)};
            Grid.SetRow(canvas,1);Add(content,canvas);Add(panel,content);
            return new Border{Child=panel,Height=54,Width=108,Background=Solid(background),CornerRadius=new CornerRadius(7)};
        }
        static SolidColorBrush Solid(string color){return new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(color));}
        void PreviewStyle(){
            Appearance.Apply(mode,hue,reduce.IsChecked==true);
            DrawStyle();Appearance.Enter(modes);
        }
        void DrawStyle(){
            modes.Children.Clear();colors.Children.Clear();
            var icons=new[]{"sun","moon","auto"};
            for(int i=0;i<Appearance.Modes.Length;i++){
                int index=i;bool selected=i==mode;
                var body=new StackPanel();
                var miniature=new Viewbox{Child=Sample(i==1||i==2&&Appearance.SystemDark()),Height=54,StretchDirection=StretchDirection.DownOnly};
                Add(body,miniature);
                var title=Symbol(icons[i],Appearance.Modes[i],selected?green:muted,13);
                title.HorizontalAlignment=HorizontalAlignment.Center;Add(body,title,8);
                var frame=new Border{Child=body,Padding=new Thickness(7),BorderThickness=new Thickness(2),
                    BorderBrush=Paint(selected?green:"Transparent"),CornerRadius=new CornerRadius(11)};
                var item=Tile(frame,()=>{mode=index;PreviewStyle();modes.Children[index].Focus();},selected?"Selected":"#F5F7FC");
                item.Margin=Space(3,0,3);
                AutomationProperties.SetName(item,Appearance.Modes[i]);
                AutomationProperties.SetItemStatus(item,selected?"已选中":"未选中");
                Add(modes,item);
            }
            for(int i=0;i<Appearance.Names.Length;i++){
                int index=i;bool selected=i==hue;
                var body=new StackPanel();
                var mark=T(selected?"✓":"",17,"White",true);mark.TextAlignment=TextAlignment.Center;
                var dot=new Border{Width=29,Height=29,Background=Solid(Appearance.Fills[i]),CornerRadius=new CornerRadius(15),Child=mark};
                Add(body,dot);
                var text=T(Appearance.Names[i],12,selected?green:muted,selected);text.TextAlignment=TextAlignment.Center;
                Add(body,text,5);
                var item=Tile(body,()=>{hue=index;PreviewStyle();colors.Children[index].Focus();},selected?"Selected":"Transparent",5);
                AutomationProperties.SetName(item,Appearance.Names[i]);AutomationProperties.SetItemStatus(item,selected?"已选中":"未选中");
                Add(colors,item);
            }
            description.Text=mode==2?"跟随 Windows 应用模式，系统切换后自动更新。":"当前预览   "+Appearance.Modes[mode]+"  /  "+Appearance.Names[hue];
        }
    }
}
