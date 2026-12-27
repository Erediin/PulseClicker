using System;
using System.IO;
using System.Xml.Linq;
using System.Linq;
using Point=System.Drawing.Point;
using System.Runtime.InteropServices;

internal sealed class MouseCaptureHook : IDisposable
{
    private const int WH_MOUSE_LL=14, WM_LBUTTONDOWN=0x0201, WM_RBUTTONDOWN=0x0204, WM_MBUTTONDOWN=0x0207, WM_XBUTTONDOWN=0x020B;
    [StructLayout(LayoutKind.Sequential)] private struct HookData { public Point Point; public uint MouseData, Flags, Time; public UIntPtr ExtraInfo; }
    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError=true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll", SetLastError=true)] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet=CharSet.Auto, SetLastError=true)] private static extern IntPtr GetModuleHandle(string name);
    private readonly HookProc callback;
    private IntPtr hook;
    public event Action<Point,bool> ClickCaptured;
    public MouseCaptureHook() { callback=OnMouse; }
    public bool Start() { if(hook!=IntPtr.Zero) return true; hook=SetWindowsHookEx(WH_MOUSE_LL,callback,GetModuleHandle(null),0); return hook!=IntPtr.Zero; }
    public void Stop() { if(hook!=IntPtr.Zero) { UnhookWindowsHookEx(hook); hook=IntPtr.Zero; } }
    private IntPtr OnMouse(int code,IntPtr message,IntPtr data) {
        int msg=message.ToInt32();
        if(code>=0 && (msg==WM_LBUTTONDOWN || msg==WM_RBUTTONDOWN || msg==WM_MBUTTONDOWN || msg==WM_XBUTTONDOWN)) {
            HookData d=(HookData)Marshal.PtrToStructure(data,typeof(HookData));
            // Ignora eventos injetados, inclusive os cliques direitos do próprio aplicativo.
            if((d.Flags & 1)==0 && ClickCaptured!=null) ClickCaptured(d.Point,msg==WM_RBUTTONDOWN);
        }
        return CallNextHookEx(hook,code,message,data);
    }
    public void Dispose() { Stop(); }
}


namespace Violet {
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Markup;
using Brush=System.Windows.Media.Brush;
using Brushes=System.Windows.Media.Brushes;
using FontFamily=System.Windows.Media.FontFamily;

class Clicker : Window {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
 readonly string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"autoclicker-settings.txt");
 readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
 readonly MouseCaptureHook hook=new MouseCaptureHook();
 readonly StackPanel settings=new StackPanel();
 readonly TextBox[] fields=new TextBox[7];
 readonly int[] max={999,59,59,999,32767,32767,1000000};
 readonly int[] modes=new int[5];
 readonly Button[][] groups=new Button[5][];
 TextBlock state,rate,info;
 Button start,stop,pick,reset;
 IntPtr handle;
 bool ready,capturing,registered;
 long done,limit,interval,next;
 readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
 const string white="#F6F3FF",muted="#B4AEC6",accent="#C1A2FF",purple="#7643DE",field="#252331";
 static readonly string[] themeNames={"Roxo","Rosa e branco","Vermelho","Preto","Azul","Verde","Tracer"};
 // Texto, secundário, destaque, ação, campo, entrada, borda, cartão,
 // fundo, contorno, estado, seleção, rolagem, foco, aviso.
 static readonly string[] palettes={
   "F6F3FF B4AEC6 C1A2FF 7643DE 252331 121119 393547 1B1925 100F17 403650 2D2344 553B87 7855B4 AD8EFF FA8072",
   "43152E 78506A A31259 FF92C3 FCE8F2 FFFFFF E6B6CF FFFFFF FFF4F9 E7B4CE FFDCEC FFBADB CB4988 BB206E B32444",
   "FFF4F5 D9B8BF FF9AAB B52241 36232B 1C1016 57313B 26181F 140C10 59303D 481C2C 84233A CE405A FF7188 FFAB84",
   "FFFFFF C0C0C0 E8E8E8 505050 232323 070707 424242 131313 000000 383838 292929 484848 828282 CFCFCF FF9292",
   "F1F8FF AFC6DE 86CCFF 205CBC 1C304B 091425 324D70 122238 091323 314D70 173457 204F88 418AE0 70BAFF FF9898",
   "EEFFF7 B0D1C2 72E8B3 096848 19392F 081A15 315B4C 112C23 071812 295143 124332 165C43 2AA577 58D9A4 FF998B",
   "FFFDF8 C4D4E2 54E6FF CB4D00 28384A 101A26 425E72 192736 0D1621 475C70 123E51 954007 FF901F FFAD48 FF9589"
 };
 static readonly string[] keys=palettes[0].Split(' ');
 static readonly System.Collections.Generic.Dictionary<string,SolidColorBrush> colors=
   new System.Collections.Generic.Dictionary<string,SolidColorBrush>();
 static SolidColorBrush PaletteSource(string c){
   SolidColorBrush brush;
   if(!colors.TryGetValue(c,out brush))
     colors[c]=brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
   return brush;
 }
 static readonly System.Collections.Generic.Dictionary<string,SolidColorBrush> views=
   new System.Collections.Generic.Dictionary<string,SolidColorBrush>();
 static Brush B(string c){
   SolidColorBrush view;
   if(!views.TryGetValue(c,out view)){
     var source=PaletteSource(c);
     view=new SolidColorBrush(source.Color);
     // A bound brush stays live even when templates try to freeze it.
     System.Windows.Data.BindingOperations.SetBinding(view,SolidColorBrush.ColorProperty,
       new System.Windows.Data.Binding("Color"){Source=source,Mode=System.Windows.Data.BindingMode.OneWay});
     views[c]=view;
   }
   return view;
 }
 int theme;
 readonly Button[] themeButtons=new Button[themeNames.Length];
 void ApplyTheme(int selected){
   theme=selected;
   var values=palettes[theme].Split(' ');
   for(int i=0;i<keys.Length;i++){
     var brush=PaletteSource("#"+keys[i]);
     brush.Color=(Color)ColorConverter.ConvertFromString("#"+values[i]);
     // WPF may freeze shared resources. Keep the editable palette private.
     Resources["Tone"+keys[i]]=brush.GetAsFrozen();
   }
   for(int i=0;i<themeButtons.Length;i++){
     var b=themeButtons[i];
     b.Background=B(i==theme?"#553B87":field);
     ((TextBlock)((StackPanel)b.Content).Children[1]).Text=themeNames[i]+(i==theme?"  ✓":"");
   }
 }
 StackPanel ThemePicker(){
   var panel=new StackPanel();
   panel.Children.Add(Label("Tema do aplicativo",15));
   for(int i=0;i<themeNames.Length;i++){
     int id=i;
     var b=themeButtons[i]=Btn("",delegate{ApplyTheme(id);SaveUI();});
     b.Margin=new Thickness(2,6,2,0);b.Padding=new Thickness(3,5,3,5);
     var line=new StackPanel{Orientation=Orientation.Horizontal};
     var sample=palettes[i].Split(' ');
     line.Children.Add(new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),
       Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+sample[12])),
       BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Margin=new Thickness(0,0,6,0)});
     line.Children.Add(Label(themeNames[i],13));b.Content=line;
     if(i==6)panel.Children.Add(b);
     else if(i%3==2)panel.Children.Add(Row(themeButtons[i-2],themeButtons[i-1],b));
   }
   ApplyTheme(theme);
   return panel;
 }
 static TextBlock Label(string s,double size=14,string color=white){
 return new TextBlock{Text=s,FontSize=size,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};}
 static Grid Row(params UIElement[] children){
 var g=new Grid();
 for(int i=0;i<children.Length;i++){
 g.ColumnDefinitions.Add(new ColumnDefinition());
 Grid.SetColumn(children[i],i);g.Children.Add(children[i]);}
 return g;}
 static DockPanel Pair(UIElement left,UIElement right){
 var d=new DockPanel(); DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(left);return d;}
 static Button Btn(string s,Action action){
 var b=new Button{Content=s,Background=B(field),Foreground=B(white),Cursor=System.Windows.Input.Cursors.Hand,MinHeight=34,Padding=new Thickness(10,6,10,6),FontWeight=FontWeights.SemiBold};
 b.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Name='face' Background='{TemplateBinding Background}' CornerRadius='9' Padding='{TemplateBinding Padding}' BorderThickness='1' BorderBrush='Transparent'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border>
 <ControlTemplate.Triggers>
 <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='BorderBrush' Value='{DynamicResource ToneAD8EFF}'/></Trigger>
 <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='face' Property='BorderBrush' Value='{DynamicResource ToneC1A2FF}'/></Trigger>
 <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.7'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>");
 b.Click+=delegate{action();};return b;}
 Border Choice(int id,params string[] names){
 var buttons=groups[id]=new Button[names.Length];
 for(int i=0;i<names.Length;i++){
 int j=i;buttons[i]=Btn(names[i],delegate{modes[id]=j;Refresh();if(id==4)Bind();});}
 return new Border{Background=B(field),CornerRadius=new CornerRadius(12),Padding=new Thickness(3),Child=Row(buttons)};}
 Border Input(int i,string unit){
 var t=fields[i]=new TextBox{Foreground=B(white),Background=Brushes.Transparent,BorderThickness=new Thickness(0),CaretBrush=B(accent),FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,MinWidth=40};
 System.Windows.Automation.AutomationProperties.SetName(t,unit);
 if(i==6)t.Width=90;
 t.TextChanged+=delegate{if(ready)ValidateFields();};
 return new Border{Child=Pair(t,Label(unit,12,muted)),Padding=new Thickness(10,6,10,6),Background=B("#121119"),BorderBrush=B("#393547"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Margin=new Thickness(3,0,3,0),MinHeight=38};}
 void Card(params FrameworkElement[] rows){
 var p=new StackPanel();
 foreach(var r in rows){if(p.Children.Count>0)r.Margin=new Thickness(0,12,0,0);p.Children.Add(r);}
 settings.Children.Add(new Border{Background=B("#1B1925"),CornerRadius=new CornerRadius(18),Padding=new Thickness(18,16,18,16),Margin=new Thickness(0,0,0,12),Child=p});}
 static Button CaptionButton(string glyph,string name,Action action){
 var button=Btn(glyph,action);
 button.FontFamily=new FontFamily("Segoe MDL2 Assets");
 button.FontSize=12;
 button.Width=38;
 button.ToolTip=name;
 button.Background=Brushes.Transparent;
 button.Foreground=B(muted);
 System.Windows.Automation.AutomationProperties.SetName(button,name);
 button.MouseEnter+=delegate{button.Background=B(name=="Fechar"?"#A13657":"#362A4D");button.Foreground=Brushes.White;};
 button.MouseLeave+=delegate{button.Background=Brushes.Transparent;button.Foreground=B(muted);};
 return button;
 }
 readonly ScaleTransform zoom=new ScaleTransform();
 readonly string uiFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"interface.txt");
 int percent=90;
 bool remember=true;
 readonly TextBlock zoomText=Label("",16,accent);
 void Fit(){
 double w=ActualWidth>0?ActualWidth:Width,h=ActualHeight>0?ActualHeight:Height;
 double scale=Math.Min(percent/100.0,Math.Min((w-46)/512,(h-36)/742));
 zoom.ScaleX=zoom.ScaleY=scale;
 zoomText.Text=percent+"%";
 }
 void ChangeScale(int value){
 percent=Math.Max(70,Math.Min(140,value));
 var area=SystemParameters.WorkArea;
 Width=Math.Min(area.Width,Math.Max(Width,556*percent/100.0+2));
 Height=Math.Min(area.Height,Math.Max(Height,776*percent/100.0+2));
 Left=Math.Max(area.Left,Math.Min(Left,area.Right-Width));
 Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-Height));
 Fit();
 }
 void SaveUI(){
 try{File.WriteAllLines(uiFile,new[]{percent.ToString(),Topmost.ToString(),remember.ToString(),
 ((int)ActualWidth).ToString(),((int)ActualHeight).ToString(),theme.ToString()});}
 catch{info.Text="Não foi possível salvar a interface.";}
 }
 static Style ScrollStyle(){
 return (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
   <Style.Triggers>
     <Trigger Property='Orientation' Value='Vertical'>
       <Setter Property='Width' Value='15'/>
       <Setter Property='Template'>
         <Setter.Value>
           <ControlTemplate TargetType='ScrollBar'>
             <Grid Background='Transparent'>
               <Grid.Resources>
                 <ControlTemplate x:Key='PageArea' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RepeatButton'>
                   <Border Background='Transparent'/>
                 </ControlTemplate>
               </Grid.Resources>
               <Border Margin='6,1,1,1' Background='{DynamicResource Tone252331}' CornerRadius='4'/>
               <Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
                 <Track.DecreaseRepeatButton>
                   <RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False' Template='{StaticResource PageArea}'/>
                 </Track.DecreaseRepeatButton>
                 <Track.Thumb>
                   <Thumb Cursor='Hand'>
                     <Thumb.Template>
                       <ControlTemplate TargetType='Thumb'>
                         <Grid Background='Transparent'>
                           <Border Name='grip' Margin='6,1,1,1' Background='{DynamicResource Tone7855B4}' CornerRadius='4'/>
                         </Grid>
                         <ControlTemplate.Triggers>
                           <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='grip' Property='Background' Value='{DynamicResource ToneAD8EFF}'/></Trigger>
                           <Trigger Property='IsDragging' Value='True'><Setter TargetName='grip' Property='Background' Value='{DynamicResource ToneC1A2FF}'/></Trigger>
                         </ControlTemplate.Triggers>
                       </ControlTemplate>
                     </Thumb.Template>
                   </Thumb>
                 </Track.Thumb>
                 <Track.IncreaseRepeatButton>
                   <RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False' Template='{StaticResource PageArea}'/>
                 </Track.IncreaseRepeatButton>
               </Track>
             </Grid>
           </ControlTemplate>
         </Setter.Value>
       </Setter>
     </Trigger>
   </Style.Triggers>
 </Style>");}
 public Clicker(){
 Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=ScrollStyle();
 Title="Pulse Clicker";MinWidth=390;MinHeight=544;Width=503;Height=701;
 try{
 var v=File.ReadAllLines(uiFile);
 percent=Math.Max(70,Math.Min(140,int.Parse(v[0])));
 Topmost=bool.Parse(v[1]);remember=bool.Parse(v[2]);
 if(v.Length>5 && (!int.TryParse(v[5],out theme)||theme<0||theme>=themeNames.Length))theme=0;
 Width=remember?Math.Max(MinWidth,int.Parse(v[3])):556*percent/100.0+2;
 Height=remember?Math.Max(MinHeight,int.Parse(v[4])):776*percent/100.0+2;
 }catch{}
 Width=Math.Min(Width,SystemParameters.WorkArea.Width);
 Height=Math.Min(Height,SystemParameters.WorkArea.Height);
 WindowStyle=WindowStyle.None;
 AllowsTransparency=true;
 WindowStartupLocation=WindowStartupLocation.CenterScreen;ResizeMode=ResizeMode.CanResize;
 System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{
 CaptionHeight=0,ResizeBorderThickness=new Thickness(7),GlassFrameThickness=new Thickness(0),
 CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
 Background=Brushes.Transparent;FontFamily=new FontFamily("Segoe UI");FontSize=13;UseLayoutRounding=true;
 var root=new DockPanel{Margin=new Thickness(22,16,22,18)};
 root.LayoutTransform=zoom;
 Fit();SizeChanged+=delegate{Fit();};
 Content=new Border{Background=B("#100F17"),
 BorderBrush=B("#403650"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Child=root};
 state=Label("Parado",14,accent);
 var title=Label("Pulse Clicker",25);title.FontWeight=FontWeights.SemiBold;
 var caption=new StackPanel{Orientation=Orientation.Horizontal};
 caption.Children.Add(new Border{Background=B("#2D2344"),CornerRadius=new CornerRadius(18),Padding=new Thickness(16,6,16,6),Margin=new Thickness(0,0,14,0),Child=state});
 var preferences=new StackPanel();
 var prefsScroll=new ScrollViewer{Content=preferences,Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 Action togglePrefs=delegate{
 bool show=prefsScroll.Visibility!=Visibility.Visible;
 prefsScroll.Visibility=show?Visibility.Visible:Visibility.Collapsed;
 settings.Visibility=show?Visibility.Collapsed:Visibility.Visible;
 title.Text=show?"Configurações":"Pulse Clicker";
 if(!show)SaveUI();
 };
 caption.Children.Add(CaptionButton("\uE713","Configurações",togglePrefs));
 caption.Children.Add(CaptionButton("\uE921","Minimizar",delegate{WindowState=WindowState.Minimized;}));
 caption.Children.Add(CaptionButton("\uE8BB","Fechar",Close));

 using(var appIcon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)){
   if(appIcon!=null){
     Icon=Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
 
   }
 }

 var head=Pair(title,caption);
 head.Background=Brushes.Transparent;
 head.MouseLeftButtonDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
 if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)DragMove();
 };
 head.MouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
 SystemCommands.ShowSystemMenu(this,PointToScreen(e.GetPosition(this)));
 };
 head.Margin=new Thickness(0,0,0,16);DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
 info=Label("",13,muted);
 start=Btn("▶    Iniciar",Toggle);start.Background=B(purple);
 stop=Btn("■    Parar",delegate{End("Parado");});stop.IsEnabled=false;
 reset=Btn("Restaurar padrões",delegate{LoadValues(null);Bind();});
 var actions=Row(start,stop,reset);
 foreach(Button b in actions.Children){b.Margin=new Thickness(3,0,3,0);b.Height=44;}
 info.Margin=new Thickness(4,2,4,12);
 var foot=new StackPanel();foot.Children.Add(info);foot.Children.Add(actions);
 DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
 var pages=new Grid();
 pages.Children.Add(new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 pages.Children.Add(prefsScroll);root.Children.Add(pages);
 var options=new StackPanel();
 preferences.Children.Add(new Border{Background=B("#1B1925"),CornerRadius=new CornerRadius(18),Padding=new Thickness(18),Child=options});
 var adjust=new StackPanel{Orientation=Orientation.Horizontal};
 zoomText.Margin=new Thickness(16,0,16,0);
 adjust.Children.Add(Btn("−",delegate{ChangeScale(percent-5);}));
 adjust.Children.Add(zoomText);
 adjust.Children.Add(Btn("+",delegate{ChangeScale(percent+5);}));
 options.Children.Add(ThemePicker());
 options.Children.Add(Pair(Label("Tamanho da interface"),adjust));
 options.Children.Add(Label("De 70% a 140%. Ao reduzir a janela, o conteúdo se ajusta para caber.",13,muted));
 Button pin=null,keep=null;
 Action update=delegate{pin.Content=Topmost?"Ativado":"Desativado";keep.Content=remember?"Ativado":"Desativado";
 pin.Background=B(Topmost?purple:field);keep.Background=B(remember?purple:field);};
 pin=Btn("",delegate{Topmost=!Topmost;update();});
 keep=Btn("",delegate{remember=!remember;update();});update();
 options.Children.Add(Pair(Label("Sempre em primeiro plano"),pin));
 options.Children.Add(Pair(Label("Lembrar tamanho da janela"),keep));
 options.Children.Add(Btn("Voltar à escala de 90%",delegate{ChangeScale(90);}));
 var back=Btn("Voltar ao Pulse Clicker",togglePrefs);back.Background=B(purple);options.Children.Add(back);
 foreach(FrameworkElement row in options.Children)row.Margin=new Thickness(0,8,0,8);
 rate=Label("",13,accent);
 var timing=new StackPanel();
 timing.Children.Add(Pair(Label("Intervalo"),rate));
 var units=Row(Input(0,"h"),Input(1,"min"),Input(2,"s"),Input(3,"ms"));
 units.Margin=new Thickness(0,12,0,0);timing.Children.Add(units);
 Card(Pair(Label("Botão do mouse"),Choice(0,"Esquerdo","Direito","Central")),
 Pair(Label("Tipo de clique"),Choice(1,"Simples","Duplo")),
 timing);
 pick=Btn("◎   Capturar ponto",Capture);pick.Foreground=B(accent);
 var coords=Row(Input(4,"X"),Input(5,"Y"),pick);
 normalTiming=timing;normalCoords=coords;
 Card(Pair(Label("Posição"),Choice(2,"Seguir cursor","Ponto fixo","Macro")),coords,MacroPanel());
 totalLabel=Label("Total de repetições");
 Card(Pair(Label("Repetição"),Choice(3,"Quantidade","Até parar")),Pair(totalLabel,Input(6,"vezes")));
 Card(Label("Atalho global para iniciar e parar"),Choice(4,"F6","F7","F8","F9","F10","F11","F12"));
 Loaded+=delegate{UpdateMarkers();};StateChanged+=delegate{UpdateMarkers();};
 try{LoadValues(File.ReadAllLines(file));}catch{LoadValues(null);}
 ReadLibrary();
 SourceInitialized+=delegate{handle=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(handle).AddHook(Messages);Bind();};
 timer.Interval=TimeSpan.FromMilliseconds(10);timer.Tick+=Tick;
 hook.ClickCaptured+=OnPhysicalClick;
 Closing+=delegate{closing=true;HideMarkers();SaveUI();};
 Closed+=delegate{timer.Stop();hook.Dispose();UnregisterHotKey(handle,1);Save();};
 }

 void LoadValues(string[] v){
 ready=false;
 if(v==null || v.Length<12)v=new[]{"0","False","0","0","1","0","False","0","0","True","100","F6"};
 modes[0]=Math.Max(0,Math.Min(2,int.Parse(v[0])));modes[1]=bool.Parse(v[1])?1:0;
 modes[2]=bool.Parse(v[6])?1:0;modes[3]=bool.Parse(v[9])?1:0;
 modes[4]=Math.Max(0,Math.Min(6,int.Parse(v[11].Substring(1))-6));
 int[] indices={2,3,4,5,7,8,10};
 for(int i=0;i<7;i++)fields[i].Text=v[indices[i]];
 steps.Clear();
 macroName.Text="";
 libraryList.Visibility=Visibility.Collapsed;
 if(v.Length>12 && v[12]=="macro"){
   modes[2]=2;
 }
 for(int i=13;i<v.Length;i++){
   if(v[i].StartsWith("name=")){macroName.Text=v[i].Substring(5);continue;}
   var parts=v[i].Split(',');
   int x,y,ms;
   if(parts.Length==3 && int.TryParse(parts[0],out x) && int.TryParse(parts[1],out y)
      && int.TryParse(parts[2],out ms) && ms>0)steps.Add(new Step(x,y,ms));
 }
 RenderSteps();ready=true;Refresh();}
 bool Save(){
 if(!Valid() && !(Macro && steps.Count==0))return false;
 try{
 var lines=new System.Collections.Generic.List<string>{modes[0].ToString(),(modes[1]==1).ToString(),fields[0].Text,fields[1].Text,fields[2].Text,fields[3].Text,(modes[2]==1).ToString(),fields[4].Text,fields[5].Text,(modes[3]==1).ToString(),fields[6].Text,"F"+(6+modes[4]),Macro?"macro":"normal"};
 foreach(var step in steps)lines.Add(step.X+","+step.Y+","+step.Delay);
 lines.Add("name="+macroName.Text.Trim());
 File.WriteAllLines(file,lines);return true;}
 catch{info.Text="Não foi possível salvar as preferências.";return false;}}
 void Refresh(){
 normalTiming.Visibility=normalCoords.Visibility=Macro?Visibility.Collapsed:Visibility.Visible;
 macroPanel.Visibility=Macro?Visibility.Visible:Visibility.Collapsed;
 totalLabel.Text=Macro?"Voltas completas":"Total de repetições";
 UpdateMarkers();
 for(int i=0;i<5;i++)for(int j=0;j<groups[i].Length;j++){
 var b=groups[i][j];b.Background=B(modes[i]==j?"#553B87":field);b.Foreground=B(modes[i]==j?white:muted);}
 for(int i=4;i<=6;i++){
 var box=(Border)((DockPanel)fields[i].Parent).Parent;
 box.IsEnabled=i==6?modes[3]==0:modes[2]==1;box.Opacity=box.IsEnabled?1:0.45;}
 ValidateFields();}
 int N(int i){return int.Parse(fields[i].Text);}
 bool Valid(){
 if(Macro){
 if(steps.Count==0){info.Text="Adicione o primeiro ponto da macro.";return false;}
 for(int i=0;i<steps.Count;i++){
 if(!steps[i].Valid){info.Text="Informe pelo menos 1 ms no ponto "+(i+1)+".";return false;}}
 }
 for(int i=0;i<7;i++){
 if(Macro && i<6)continue;
 int n;
 if(!int.TryParse(fields[i].Text,out n)||n>max[i]||n<(i==6?1:i==4||i==5?-32768:0)){
 rate.Text="";info.Text="Confira o campo "+fields[i].GetValue(System.Windows.Automation.AutomationProperties.NameProperty)+" (máximo "+max[i]+").";return false;}}
 if(Macro)return true;
 interval=N(0)*3600000L+N(1)*60000+N(2)*1000+N(3);
 rate.Text=interval==0?"Informe um intervalo":interval<16?"O Windows pode limitar a velocidade":(1000.0/interval).ToString("0.####")+" ciclos/s";
 return interval>0;}
 void ValidateFields(){
 info.Text=registered?"F"+(6+modes[4])+" inicia ou para. Botão direito também para.":"Escolha um atalho disponível.";
 start.IsEnabled=Valid()&&registered&&!capturing&&!timer.IsEnabled;}
 void Bind(){
 if(handle==IntPtr.Zero)return;
 UnregisterHotKey(handle,1);registered=RegisterHotKey(handle,1,0x4000,(uint)(117+modes[4]));ValidateFields();}
 IntPtr Messages(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
 if(msg==0x312){handled=true;Toggle();}return IntPtr.Zero;}
 sealed class Step {
   public readonly int X,Y;
   public int Delay;
   public bool Valid=true;
   public Step(int x,int y,int ms){X=x;Y=y;Delay=ms;}
 }
 readonly System.Collections.Generic.List<Step> steps=new System.Collections.Generic.List<Step>();
 readonly System.Collections.Generic.List<Window> markers=new System.Collections.Generic.List<Window>();
 readonly StackPanel macroPanel=new StackPanel(), rows=new StackPanel();
 readonly ScrollViewer list=new ScrollViewer{MaxHeight=140,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 FrameworkElement normalTiming,normalCoords;
 TextBlock totalLabel;
 Button show;
 bool Macro {get{return modes[2]==2;}}
 bool marks=true,closing;
 int index,session;
 readonly string libraryFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"macros.xml");
 XElement library=new XElement("macros");
 readonly TextBox macroName=new TextBox{MaxLength=48,Background=B(field),Foreground=B(white),
   BorderThickness=new Thickness(0),Padding=new Thickness(8,4,8,4),CaretBrush=B(accent),
   VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
 readonly StackPanel savedRows=new StackPanel();
 readonly ScrollViewer libraryList=new ScrollViewer{MaxHeight=146,Visibility=Visibility.Collapsed,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 Button libraryButton,saveButton;
 bool confirming;
 bool Confirm(string question){
   confirming=true;
   try{return MessageBox.Show(this,question,"Macros",MessageBoxButton.YesNo,
     MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
   finally{confirming=false;}
 }
 void ReadLibrary(){
   try{
     if(File.Exists(libraryFile))library=XElement.Load(libraryFile);
     if(library.Name!="macros")throw new InvalidDataException();
     RenderLibrary();
   }catch{
     libraryButton.IsEnabled=saveButton.IsEnabled=false;
     libraryButton.Content="Erro ao ler macros.xml";
   }
 }
 void RenderLibrary(){
   savedRows.Children.Clear();
   var items=library.Elements("macro").OrderBy(x=>(string)x.Attribute("name")).ToList();
   libraryButton.Content="Macros salvas ("+items.Count+")   ▾";
   if(items.Count==0)savedRows.Children.Add(Label("Digite um nome e salve a primeira sequência.",13,muted));
   foreach(var item in items){
     var entry=item;
     string name=(string)entry.Attribute("name");
     var open=Btn("",delegate{OpenMacro(entry);});
     open.Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis};
     open.ToolTip=name+" • "+entry.Elements("point").Count()+" pontos";
     var delete=Btn("Excluir",delegate{
       if(Confirm("Excluir a macro “"+name+"” da lista?")){
         var copy=new XElement(library);
         FindMacro(copy,name).Remove();
         WriteLibrary(copy,"Macro excluída. Os pontos na tela foram mantidos.");
       }
     });
     delete.Foreground=B("#FA8072");
     var row=Pair(open,delete);row.Margin=new Thickness(0,2,0,2);savedRows.Children.Add(row);
   }
 }
 static XElement FindMacro(XElement root,string name){
   return root.Elements("macro").FirstOrDefault(x=>string.Equals((string)x.Attribute("name"),name,StringComparison.OrdinalIgnoreCase));
 }
 bool WriteLibrary(XElement copy,string message){
   string temp=libraryFile+"."+Guid.NewGuid()+".tmp";
   try{
     copy.Save(temp);
     if(File.Exists(libraryFile))File.Replace(temp,libraryFile,null);
     else File.Move(temp,libraryFile);
     library=copy;RenderLibrary();info.Text=message;return true;
   }catch{info.Text="Não foi possível salvar macros.xml.";return false;}
   finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}}
 }
 XElement Snapshot(string name){
   return new XElement("macro",new XAttribute("name",name),new XAttribute("button",modes[0]),
     new XAttribute("double",modes[1]),new XAttribute("repeat",modes[3]),new XAttribute("count",fields[6].Text),
     steps.Select(p=>new XElement("point",new XAttribute("x",p.X),new XAttribute("y",p.Y),new XAttribute("ms",p.Delay))));
 }
 void SaveMacro(){
   string name=macroName.Text.Trim();
   if(name.Length==0){info.Text="Digite um nome para a macro.";macroName.Focus();return;}
   if(!Valid())return;
   var copy=new XElement(library);
   var old=FindMacro(copy,name);
   if(old!=null){
     if(!Confirm("Substituir a macro “"+name+"” pelos pontos e ajustes atuais?"))return;
     old.Remove();
   }
   copy.Add(Snapshot(name));
   if(WriteLibrary(copy,"Macro salva: "+name)){
     macroName.Text=name;libraryList.Visibility=Visibility.Collapsed;Save();
   }
 }
 bool CanReplace(){
   if(steps.Count==0)return true;
   var current=FindMacro(library,macroName.Text.Trim());
   return (current!=null && steps.All(p=>p.Valid) && XElement.DeepEquals(current,Snapshot(macroName.Text.Trim())))
     || Confirm("Descartar as alterações não salvas da sequência atual?");
 }
 void OpenMacro(XElement entry){
   try{
     var points=entry.Elements("point").Select(p=>new Step((int)p.Attribute("x"),(int)p.Attribute("y"),(int)p.Attribute("ms"))).ToList();
     int button=(int)entry.Attribute("button"),twice=(int)entry.Attribute("double"),
       repeat=(int)entry.Attribute("repeat"),count=(int)entry.Attribute("count");
     if(points.Count==0||points.Any(p=>p.Delay<1)||button<0||button>2||twice<0||twice>1||
        repeat<0||repeat>1||count<1||count>max[6])throw new InvalidDataException();
     if(!CanReplace())return;
     HideMarkers();steps.Clear();steps.AddRange(points);
     modes[0]=button;modes[1]=twice;modes[3]=repeat;fields[6].Text=count.ToString();
     macroName.Text=(string)entry.Attribute("name");
     libraryList.Visibility=Visibility.Collapsed;
     RenderSteps();list.ScrollToTop();Refresh();Save();
   }catch{info.Text="Não foi possível carregar essa macro. Confira macros.xml.";}
 }
 StackPanel MacroPanel(){
   libraryButton=Btn("Macros salvas",delegate{
     libraryList.Visibility=libraryList.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
   });
   var fresh=Btn("Nova macro",delegate{
     if(!CanReplace())return;
     steps.Clear();macroName.Clear();libraryList.Visibility=Visibility.Collapsed;
     RenderSteps();Refresh();Save();macroName.Focus();
   });
   macroPanel.Children.Add(Row(libraryButton,fresh));
   libraryList.Content=savedRows;macroPanel.Children.Add(libraryList);
   saveButton=Btn("Salvar",SaveMacro);saveButton.Foreground=B(accent);
   var naming=new DockPanel{Margin=new Thickness(0,6,0,8)};
   naming.Children.Add(Label("Nome",13,muted));
   DockPanel.SetDock(saveButton,Dock.Right);naming.Children.Add(saveButton);naming.Children.Add(macroName);
   macroPanel.Children.Add(naming);
   show=Btn("Ocultar números",delegate{marks=!marks;UpdateMarkers();});
   var add=Btn("+   Adicionar ponto",Capture);
   add.Background=B(purple);
   macroPanel.Children.Add(Row(add,show));
   var hint=Label("Ordem e posição                     Pausa após o clique (ms)",12,muted);
   hint.Margin=new Thickness(0,8,0,4);
   macroPanel.Children.Add(hint);
   list.Content=rows;macroPanel.Children.Add(list);
   return macroPanel;
 }
 void RenderSteps(){
   rows.Children.Clear();
   foreach(var item in steps){
     Step step=item;
     int number=rows.Children.Count+1;
     var delay=new TextBox{Text=step.Delay.ToString(),Width=92,VerticalContentAlignment=VerticalAlignment.Center,
         Padding=new Thickness(8,3,8,3),Background=B(field),Foreground=B(white),CaretBrush=B(accent),BorderThickness=new Thickness(0)};
     System.Windows.Automation.AutomationProperties.SetName(delay,"Pausa do ponto "+number+" em ms");
     step.Valid=true;
     delay.TextChanged+=delegate{
       int ms;
       step.Valid=int.TryParse(delay.Text,out ms)&&ms>0;
       if(step.Valid)step.Delay=ms;
       delay.Foreground=step.Valid?B(white):B("#FA8072");
       if(ready)ValidateFields();
     };
     var remove=Btn("×",delegate{steps.Remove(step);RenderSteps();Refresh();});
     remove.ToolTip="Remover ponto "+number;
     var tools=new StackPanel{Orientation=Orientation.Horizontal};
     tools.Children.Add(delay);tools.Children.Add(Label("  ms    ",13,muted));tools.Children.Add(remove);
     var line=Pair(Label(number+"    X "+step.X+"     Y "+step.Y),tools);
     line.Margin=new Thickness(0,2,0,2);rows.Children.Add(line);
   }
 }
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int key);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int key,int value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
 void HideMarkers(){
   foreach(var marker in markers)marker.Close();
   markers.Clear();
 }
 void UpdateMarkers(){
   show.Content=marks?"Ocultar números":"Mostrar números";
   if(!Macro||!marks||closing||timer.IsEnabled||!IsVisible||WindowState==WindowState.Minimized){
     HideMarkers();return;
   }
   if(markers.Count>steps.Count)HideMarkers();
   for(int i=markers.Count;i<steps.Count;i++){
     var s=steps[i];
     var number=Label((i+1).ToString(),13);
     number.Foreground=Brushes.White;number.FontWeight=FontWeights.Bold;number.HorizontalAlignment=HorizontalAlignment.Center;
     var marker=new Window{Width=30,Height=30,WindowStyle=WindowStyle.None,AllowsTransparency=true,
       Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,
       ShowActivated=false,Focusable=false,IsHitTestVisible=false,
       Content=new Border{CornerRadius=new CornerRadius(15),Background=B("#DC243C"),BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Child=number}};
     var hwnd=new WindowInteropHelper(marker).EnsureHandle();
     // WS_EX_TRANSPARENT | WS_EX_NOACTIVATE em janela em camadas.
     SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x20|0x08000000);
     marker.Show();
     var scale=PresentationSource.FromVisual(marker).CompositionTarget.TransformToDevice;
     SetWindowPos(hwnd,IntPtr.Zero,s.X-(int)Math.Round(15*scale.M11),s.Y-(int)Math.Round(15*scale.M22),0,0,0x15);
     markers.Add(marker);
   }
 }
 void OnPhysicalClick(System.Drawing.Point p,bool right){
   if(!capturing && !(right && timer.IsEnabled))return;
   int current=session;
   Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
     if(closing||session!=current)return;
     if(!capturing){End("Parado");return;}
     if(stop.IsMouseOver||right){End("Parado");return;}
     End("Parado");
     if(Macro){
       steps.Add(new Step(p.X,p.Y,steps.Count==0?500:steps[steps.Count-1].Delay));
       RenderSteps();list.ScrollToEnd();
     }else{
       modes[2]=1;fields[4].Text=p.X.ToString();fields[5].Text=p.Y.ToString();
     }
     Refresh();
     if(Save())info.Text="Ponto salvo em X "+p.X+"   Y "+p.Y;
   }));
 }
 void LockControls(){
 settings.IsEnabled=reset.IsEnabled=start.IsEnabled=false;stop.IsEnabled=true;}
 void Capture(){
 if(!hook.Start()){info.Text="Captura indisponível.";return;}
 done=0;capturing=true;LockControls();state.Text="Capturando";info.Text="Clique no ponto desejado. Botão direito ou atalho cancela.";}
 void End(string s){
 session++;timer.Stop();hook.Stop();capturing=false;settings.IsEnabled=reset.IsEnabled=true;UpdateMarkers();
 stop.IsEnabled=false;state.Text=s;ValidateFields();
 if(done>0)info.Text="Repetições concluídas  "+done+(limit>0?" de "+limit:"");}
 void Toggle(){
 if(confirming)return;
 if(timer.IsEnabled||capturing){End("Parado");return;}
 if(!registered||!Valid())return;
 if(!hook.Start()){info.Text="Não foi possível monitorar o botão direito.";return;}
 HideMarkers();index=0;done=next=0;limit=modes[3]==1?0:N(6);LockControls();state.Text="Ativo";watch.Restart();timer.Start();}
 void Tick(object sender,EventArgs e){
 if(!timer.IsEnabled||watch.ElapsedMilliseconds<next)return;
 Step step=Macro?steps[index]:null;
 if(modes[2]!=0&&!SetCursorPos(Macro?step.X:N(4),Macro?step.Y:N(5))){End("Parado");info.Text="Ponto indisponível.";return;}
 uint down=(uint)(2<<(2*modes[0]));
 for(int j=0;j<=modes[1];j++){mouse_event(down,0,0,0,UIntPtr.Zero);mouse_event(down*2,0,0,0,UIntPtr.Zero);}
 if(Macro){
   next=watch.ElapsedMilliseconds+step.Delay;
   if(++index==steps.Count){index=0;done++;}
 }else{
   done++;next+=interval;if(next<watch.ElapsedMilliseconds)next=watch.ElapsedMilliseconds+interval;
 }
 info.Text=(Macro?"Voltas  "+done+"   Ponto "+(index+1)+"/"+steps.Count:"Concluídas  "+done)+"     F"+(modes[4]+6)+" ou botão direito para parar"; 
 if(limit>0 && done==limit)End("Concluído");}
 [STAThread]static void Main(){new Application().Run(new Clicker());}
}
}
