using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

internal static class Appearance {
    internal static readonly string[] Modes={"浅色","深色","跟随系统"};
    internal static readonly string[] Names={"海蓝","翡翠","紫罗兰","玫瑰","琥珀"};
    internal static readonly string[] Fills={"#0964CC","#007767","#7544C6","#B52B64","#A54E08"};
    static readonly string[] Bright={"#7BBAFF","#58DEC2","#C1A2FF","#FF94BD","#FFC27C"};
    static readonly string[] Light={"#E4EFFF","#DAF4EC","#EFE7FF","#FCE4F0","#FFEDD7"};
    static readonly string[] Deep={"#203B59","#153F3C","#3A2C59","#502C41","#503722"};
    static readonly string[] Ends={"#286FD8","#00806D","#8153CF","#BE3974","#AB570F"};
    static readonly string[] Banners={"#172B4E","#103C3D","#302454","#45233B","#443023"};
    static readonly Dictionary<string,SolidColorBrush> Colors=new Dictionary<string,SolidColorBrush>();
    static readonly LinearGradientBrush Hero=new LinearGradientBrush();
    static readonly string[] Resources={"Surface","Text","Muted","Line","Field","Soft","Link","Selected","Fill","Hover","Ring","Thumb"};
    internal static bool Dark {get;private set;}
    internal static int Mode {get;private set;}
    internal static int Hue {get;private set;}
    internal static bool Reduced {get;private set;}
    internal static bool CanAnimate {get{return !Reduced&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;}}
    internal static bool SystemDark(){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key!=null&&Object.Equals(key.GetValue("AppsUseLightTheme"),0);
        }catch(Exception){return false;}
    }
    static Color Parse(string value){return (Color)ColorConverter.ConvertFromString(value);}
    static string Resolve(string key){
        switch(key){
            case "Surface":return Dark?"#222631":"#FFFFFF";
            case "Canvas":case "#F4F5F9":return Dark?"#151820":"#F4F5F9";
            case "Text":case "#1D2130":return Dark?"#F0F2F7":"#1D2130";
            case "Muted":case "#5C6577":case "#626979":return Dark?"#AFB9CB":"#596479";
            case "Line":case "#D4D9E4":case "#DDE2EC":case "#E2E5ED":case "#D8E6EB":return Dark?"#414858":"#D4DAE6";
            case "Thumb":return Dark?"#596274":"#BCC5D5";
            case "Field":return Dark?"#191D26":"#FFFFFF";
            case "Fill":case "#1876F0":return Fills[Hue];
            case "Link":case "#0863CE":return Dark?Bright[Hue]:Fills[Hue];
            case "Ring":return Bright[Hue];
            case "Hover":return (Dark?"#27":"#17")+Bright[Hue].Substring(1);
            case "#172846":return Banners[Hue];
            case "#A4D4FF":case "#B7DFFF":return Light[Hue];
            case "#1D4557":case "#244457":return "#33FFFFFF";
            case "#E9EDF5":return Dark?"#1A1E29":"#E9EDF5";
            case "#FCFCFE":return Dark?"#1E222C":"#FCFCFE";
            case "#EBEEF4":case "#DDE3EF":return Dark?"#171C25":"#E8ECF3";
            case "#E7F0FD":case "#E6EFFF":return Dark?"#253C5F":"#E6EFFF";
            case "#3263AE":return Dark?"#8BBCFF":"#3263AE";
            case "#7352AF":return Dark?"#CBB1FF":"#7352AF";
            case "#F0EBFC":case "#EFE9FC":case "#E7E9F8":return Dark?"#3A3055":key;
            case "#BF5225":case "#A34712":case "#9B591B":return Dark?"#FFB673":key;
            case "#B34532":return Dark?"#FF9E90":key;
            case "#FCEAE5":case "#FDEDE9":return Dark?"#4C2C30":key;
            case "#AB6900":case "#AC6400":case "#BC7600":return Dark?"#FFD061":key;
            case "#FEF0DD":case "#FFF0DC":case "#FFF1CA":case "#FFF1E2":case "#FFF2E4":
            case "#FFF3E5":case "#FCE8D8":case "#FCE9D9":return Dark?"#473422":key;
            case "Selected":case "#D9E6FB":case "#DDEBFF":case "#DDF4EB":case "#DEF5EE":
            case "#DFECFF":case "#E0EEFF":case "#E0F3ED":case "#DFF4ED":case "#E0F4EF":
            case "#E3EEFF":case "#E7F0FF":case "#E7EFFD":case "#EAF2FF":case "#E6F0FF":
            case "#EFF5FE":case "#D5F2E9":case "#D6EFE7":case "#DAF2EA":case "#E3F4EF":
            case "#E5F4F0":return Dark?Deep[Hue]:Light[Hue];
            case "Soft":case "#E7EEF2":case "#DEE9EF":case "#DFE8EC":case "#E3EBF0":
            case "#E6EFF3":case "#EAF1F6":case "#EDF0F5":return Dark?"#343B4B":"#EAF0F6";
            case "#F0F2F7":case "#F0F5FD":case "#F1F4FA":case "#F1F6F8":case "#F2F6FC":
            case "#F3F6FC":case "#F3F7F9":case "#F4F5F8":case "#F4F7F9":case "#F5F7FA":
            case "#F5F7FC":return Dark?"#2C3240":key;
            default:return key;
        }
    }
    internal static SolidColorBrush Brush(string token){
        SolidColorBrush brush;
        if(!Colors.TryGetValue(token,out brush)){
            brush=new SolidColorBrush(Parse(Resolve(token)));
            Colors.Add(token,brush);
        }
        return brush;
    }
    internal static SolidColorBrush Background(string token){
        return Brush(token=="White"?"Surface":token=="#0863CE"?"Fill":token);
    }
    internal static Brush Gradient(){
        if(Hero.GradientStops.Count==0){
            Hero.EndPoint=new Point(1,0.45);
            Hero.GradientStops.Add(new GradientStop(Parse(Fills[Hue]),0));
            Hero.GradientStops.Add(new GradientStop(Parse(Ends[Hue]),1));
        }
        return Hero;
    }
    internal static void Apply(DesktopOptions options){
        Apply(options.Mode,options.Hue,options.ReduceMotion);
    }
    internal static void Apply(int mode,int hue,bool reduced){
        Mode=mode>=0&&mode<Modes.Length?mode:0;
        Hue=hue>=0&&hue<Names.Length?hue:0;
        Reduced=reduced;
        Dark=Mode==1||(Mode==2&&SystemDark());
        foreach(var pair in Colors){
            var color=Parse(Resolve(pair.Key));
            if(pair.Value.Color!=color)pair.Value.Color=color;
        }
        Gradient();
        Hero.GradientStops[0].Color=Parse(Fills[Hue]);
        Hero.GradientStops[1].Color=Parse(Ends[Hue]);
        if(Application.Current!=null){
            // WPF freezes dictionary entries. Keep the live brushes used by existing windows separate.
            foreach(var role in Resources)Application.Current.Resources["PB."+role]=Brush(role).CloneCurrentValue();
        }
    }
    internal static void FollowSystem(){
        if(Mode==2&&SystemDark()!=Dark)Apply(Mode,Hue,Reduced);
    }
    internal static void Enter(FrameworkElement element){
        if(!element.IsLoaded||!CanAnimate)return;
        var fade=new DoubleAnimation(0.70,1,TimeSpan.FromMilliseconds(155)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        element.BeginAnimation(UIElement.OpacityProperty,fade,HandoffBehavior.SnapshotAndReplace);
    }
}
