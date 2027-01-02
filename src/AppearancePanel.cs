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
        internal bool compactHome;
        readonly UniformGrid layouts=new UniformGrid{Columns=2};
        void ChooseLayout(bool compact){
            compactHome=compact;
            foreach(Button b in layouts.Children){
                bool active=(bool)b.Tag==compact;
                b.Background=Paint(active?"Selected":"#F4F5F8");
                b.Foreground=Paint(active?green:muted);
                b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
                b.Content=(active?"✓  ":"")+AutomationProperties.GetName(b);
                AutomationProperties.SetItemStatus(b,active?"已选中":"未选中");
            }
        }
        readonly StackPanel appearance=new StackPanel();
        readonly UniformGrid modes=new UniformGrid{Columns=3},colors=new UniformGrid{Columns=5};
        readonly ScrollViewer page=Scroll(null);
        Button appearanceTab,desktopTab,helpTab,securityTab;
        StackPanel desktopPage,helpPage,securityPage;
        readonly TextBlock description=T("",12,muted);
        internal void Tab(bool visual){ShowPage(visual?appearanceTab:desktopTab);}
        internal void ShowHelp(){ShowPage(helpTab);}
        internal void ShowSecurity(){ShowPage(securityTab);}
        void ShowPage(Button active){
            if(appearanceTab==null)return;
            page.Content=active==appearanceTab?appearance:active==desktopTab?desktopPage:active==securityTab?securityPage:helpPage;
            page.ScrollToTop();
            foreach(var item in new[]{appearanceTab,desktopTab,securityTab,helpTab}){
                bool selected=item==active;
                item.Background=Paint(selected?"Surface":"Transparent");
                item.Foreground=Paint(selected?green:muted);
                item.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                AutomationProperties.SetItemStatus(item,selected?"当前页面":"");
            }
            Appearance.Enter(page);
        }
        void BuildTabs(StackPanel form,DesktopOptions value){
            desktopPage=form;
            var tabs=new UniformGrid{Columns=4};
            appearanceTab=B("外观",()=>Tab(true));
            desktopTab=B("启动与提醒",()=>Tab(false));
            securityTab=B("安全",ShowSecurity);
            securityPage=BuildSecurity(value);
            helpPage=HelpContent();
            helpTab=B("使用帮助",ShowHelp);
            foreach(var item in new[]{appearanceTab,desktopTab,securityTab,helpTab}){
                item.Margin=Space();item.Padding=Space(3,7,3,7);Add(tabs,item);
            }
            var bar=Box(tabs,"#EBEEF4",3,11);bar.Margin=Space(0,0,0,13);
            DockPanel.SetDock(bar,Dock.Top);Add(Root,bar);Add(Root,page);
            mode=value.Mode>=0&&value.Mode<Appearance.Modes.Length?value.Mode:0;
            hue=value.Hue>=0&&value.Hue<Appearance.Names.Length?value.Hue:0;
            var home=new StackPanel();
            Add(home,Symbol("layers","首页布局",ink,15));
            foreach(bool compact in new[]{false,true}){
                string label=compact?"紧凑清单":"双栏概览";
                var button=B(label,()=>ChooseLayout(compact));
                button.Tag=compact;button.Margin=compact?Space(4):Space(0,0,4);
                AutomationProperties.SetName(button,label);
                Add(layouts,button);
            }
            ChooseLayout(value.CompactHome);
            Add(home,layouts,9);
            Add(home,Note("双栏并排显示常用入口和到期事项。紧凑模式把常用入口放在清单上方。保存后生效。"),6);
            Add(appearance,Box(home,"White",14,14));
            var pane=new StackPanel();
            Add(pane,Symbol("palette","外观模式",ink,15));
            Add(pane,modes,12);
            Add(pane,description,10);
            Add(appearance,Box(pane,"White",16,14),12);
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
                mode=0;hue=0;reduce.IsChecked=false;ChooseLayout(false);PreviewStyle();
            },"Transparent",green);reset.Margin=Space();reset.Padding=Space(6,5,6,5);
            Add(appearance,Pair(Note("主题即时预览 · 取消可恢复"),reset),9);
            DrawStyle();
            Tab(true);
        }
        static StackPanel HelpContent(){
            var help=new StackPanel();
            var keys=new StackPanel();
            Add(keys,Symbol("bolt","常用快捷键",ink,15));
            string[][] commands={
                new[]{"新手指引","F1"},new[]{"搜索当前目录，首页搜索全部资产","Ctrl + F"},
                new[]{"快捷操作","Ctrl + K"},new[]{"新增资产","Ctrl + N"},
                new[]{"收藏或取消收藏","Ctrl + D"},new[]{"分组与标签","Ctrl + G"},
                new[]{"保存编辑","Ctrl + S"},new[]{"设置中心","Ctrl + ,"}
            };
            foreach(var command in commands){
                var cap=Box(T(command[1],12,green,true),"Selected",4,6);
                cap.MinWidth=68;((TextBlock)cap.Child).TextAlignment=TextAlignment.Center;
                Add(keys,Pair(T(command[0],13,ink),cap),6);
            }
            Add(help,Box(keys,"White",17,14));
            var backup=new StackPanel();
            Add(backup,Symbol("backup","换电脑前",ink,15));
            Add(backup,T("资产备份不含密码、API 密钥、SSH 私钥或备注。",13,amber,true),10);
            Add(backup,Note("请单独保管这些内容。需要 SSH 时，在新电脑申请访问，由原电脑批准，导入授权文件后再恢复资产。只迁移资料可直接验证与恢复。"),6);
            Add(help,Box(backup,"White",17,14),12);
            var local=new StackPanel();
            Add(local,Symbol("laptop","本机数据与版本",ink,15));
            Add(local,Note("账簿与当前 Windows 账户关联。最小化不会锁定，离开电脑前请锁定到托盘或退出。"),9);
            Add(local,Note(@"数据目录    %LOCALAPPDATA%\PortBook\Community"),7);
            Add(local,Note("同一电脑升级时，保存编辑后从托盘完全退出，再替换原目录中的程序。"),6);
            Add(local,T("PortBook  "+Edition+"    ·    Windows x64",12,green,true),10);
            Add(help,Box(local,"White",17,14),12);
            return help;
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
