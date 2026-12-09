using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Media.Animation;
namespace LarpDashboard {partial class Launcher {
 TextBlock currentBuild,latestBuild;Button dashboardUpdate;string dashboardState;
 BitmapImage BrandImage(string name){using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=stream;b.EndInit();b.Freeze();return b;}}
 Border Glass(UIElement child){return new Border{Child=child,Padding=new Thickness(14,10,14,10),Margin=new Thickness(4),CornerRadius=new CornerRadius(16),Background=new SolidColorBrush(Color.FromArgb(225,48,15,66)),BorderBrush=new SolidColorBrush(Color.FromArgb(210,245,144,218)),BorderThickness=new Thickness(1)};}
 TextBlock Caption(string text,int size){return new TextBlock{Text=text,FontSize=size,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4)};}
 void BuildReferenceDashboard(StackPanel home,Dictionary<string,string> ini,Dictionary<string,string> profile){
  var logo=new Image{Source=BrandImage("BrandLogo.png"),Height=200,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,8)};home.Children.Add(logo);
  var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,8,0,4)};
  var cp=new StackPanel();cp.Children.Add(Caption("Console profile",16));cp.Children.Add(Caption("Series S uses the title’s lower console profile.",11));console=new ComboBox{ItemsSource=new[]{"Series X","Series S"},SelectedItem=profile.ContainsKey("launcher/console")?profile["launcher/console"]:"Series X",MinHeight=42};cp.Children.Add(console);cards.Children.Add(Glass(cp));
  var update=new StackPanel();var versions=new Grid();versions.ColumnDefinitions.Add(new ColumnDefinition());versions.ColumnDefinitions.Add(new ColumnDefinition());var left=new StackPanel();left.Children.Add(new TextBlock{Text="CURRENT VERSION",FontSize=10.5,Opacity=0.7,Margin=new Thickness(0,0,0,2)});currentBuild=Caption(InstalledTag(),16);left.Children.Add(currentBuild);versions.Children.Add(left);var right=new StackPanel{Margin=new Thickness(14,0,0,0)};right.Children.Add(new TextBlock{Text="LATEST VERSION",FontSize=10.5,Opacity=0.7,Margin=new Thickness(0,0,0,2)});latestBuild=Caption("Not checked",16);right.Children.Add(latestBuild);Grid.SetColumn(right,1);versions.Children.Add(right);update.Children.Add(versions);
  dashboardUpdate=new Button{Content="Check for updates",MinHeight=30,Margin=new Thickness(0,14,0,0),FontSize=13,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(28,4,28,4)};dashboardUpdate.Click+=async(s,e)=>{if(latestRelease!=null&&dashboardState=="update")await DownloadUpdate(true);else await CheckUpdates(true);};update.Children.Add(dashboardUpdate);cards.Children.Add(Glass(update));
  var upscale=new StackPanel();upscale.Children.Add(Caption("Current Upscaler Settings",16));summary=new TextBlock{Text=Summary(ini),FontSize=12.5,LineHeight=18,TextWrapping=TextWrapping.Wrap};upscale.Children.Add(summary);cards.Children.Add(Glass(upscale));home.Children.Add(cards);
  cards.Loaded+=(s,e)=>{int i=0;foreach(FrameworkElement card in cards.Children){var t=new TranslateTransform(0,10);card.RenderTransform=t;var d=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(200)){BeginTime=TimeSpan.FromMilliseconds(i*45)};card.BeginAnimation(UIElement.OpacityProperty,d);t.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(200)){BeginTime=TimeSpan.FromMilliseconds(i++*45),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}};
  intro=new CheckBox{Content="Skip intro",IsChecked=!profile.ContainsKey("launcher/skip_intro")||profile["launcher/skip_intro"]=="true",FontSize=15,Margin=new Thickness(10)};((ContentControl)window.FindName("IntroHost")).Content=intro;
  window.SizeChanged+=(s,e)=>{double h=Math.Max(90,Math.Min(260,window.ActualHeight-640));logo.Height=h;};
 }
 string InstalledTag(){var text=Updates.Installed(root);var t=System.Text.RegularExpressions.Regex.Match(text,@"tag (v\d+\.\d+[^\s),]*)");if(t.Success)return t.Groups[1].Value;var b=System.Text.RegularExpressions.Regex.Match(text,@"(v\d+\.\d+[^\s]*) build (\d+)");if(b.Success)return b.Groups[1].Value+"-"+b.Groups[2].Value;var m=System.Text.RegularExpressions.Regex.Match(text,@"v\d+\.\d+[^\s]*");return m.Success?m.Value:"Unverified";}
 void SetDashboardRelease(string state,Release r){if(latestBuild==null)return;dashboardState=state;latestBuild.Text=r.Tag;currentBuild.Text=InstalledTag();dashboardUpdate.Content=state=="current"?"✓ Up to Date":state=="update"?"↓ Update Now":state=="ahead"?"Newer build installed":"Review build / check";dashboardUpdate.IsEnabled=state!="current"&&state!="ahead";if(state=="update")dashboardUpdate.Background=(Brush)window.FindResource("Sunset");}
 bool navOpen=true;
 void SelectPage(string name){Func<object,bool> has=null;has=h=>{var str=h as string;if(str!=null)return string.Equals(str.Trim(),name,StringComparison.OrdinalIgnoreCase);var tb=h as TextBlock;if(tb!=null)return string.Equals(tb.Text.Trim(),name,StringComparison.OrdinalIgnoreCase);var p=h as Panel;if(p!=null)return p.Children.Cast<object>().Any(has);var d=h as Decorator;if(d!=null)return has(d.Child);var c=h as ContentControl;return c!=null&&has(c.Content);};var t=tabs.Items.Cast<TabItem>().FirstOrDefault(x=>has(x.Header));if(t!=null)tabs.SelectedItem=t;else status.Text=name+" isn't available until the Larp folder is loaded.";}
 EventHandler navTick;
 void ToggleNav(){
  var col=tabs.Template.FindName("NavColumn",tabs) as ColumnDefinition;var host=tabs.Template.FindName("NavHost",tabs) as FrameworkElement;if(col==null)return;
  navOpen=!navOpen;if(navTick!=null)CompositionTarget.Rendering-=navTick;
  double from=col.ActualWidth,to=navOpen?218:0;var clock=System.Diagnostics.Stopwatch.StartNew();var loc=(Border)window.FindName("LocationBar");var warm=(Border)window.FindName("WarmCard");
  navTick=(s,e)=>{double k=Math.Min(1,clock.Elapsed.TotalMilliseconds/260);double ease=k<0.5?4*k*k*k:1-Math.Pow(-2*k+2,3)/2;double w=from+(to-from)*ease;
   col.Width=new GridLength(w);if(host!=null)host.Opacity=Math.Max(0,Math.Min(1,w/218));
   loc.Margin=new Thickness(18+w,12,28,8);if(warm!=null)warm.Margin=new Thickness(22+w,15,30,0);
   if(k>=1){CompositionTarget.Rendering-=navTick;navTick=null;var t=tabs.SelectedItem as TabItem;if(t!=null&&navOpen)MoveNav(t);}};
  CompositionTarget.Rendering+=navTick;
 }
 void InitReferenceDesign(){
  ((Button)window.FindName("NavToggle")).Click+=(s,e)=>ToggleNav();
  ((Button)window.FindName("JumpControls")).Click+=(s,e)=>SelectPage("Controls");
  ((Button)window.FindName("JumpSaves")).Click+=(s,e)=>SelectPage("Saves");
  ((Button)window.FindName("JumpTrainers")).Click+=(s,e)=>SelectPage("Trainers");
  ((Image)window.FindName("WindowBackdrop")).Source=BrandImage("WorldBackground.png");((Image)window.FindName("HeaderLogo")).Source=BrandImage("BrandLogo.png");((Button)window.FindName("Browse")).Background=(Brush)window.FindResource("Sunset");((Button)window.FindName("Reload")).Background=(Brush)window.FindResource("Sunset");
  tabs.SelectionChanged+=(s,e)=>{if(e.Source!=tabs)return;window.Dispatcher.BeginInvoke(new Action(()=>{var tab=tabs.SelectedItem as TabItem;if(tab==null)return;var content=tab.Content as FrameworkElement;if(content!=null){var motion=new TranslateTransform(0,10);content.RenderTransform=motion;content.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(200)));motion.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(200)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}MoveNav(tab);}));};
  window.SizeChanged+=(s,e)=>{var t=tabs.SelectedItem as TabItem;if(t!=null)MoveNav(t);};
  tabs.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>{var t=tabs.SelectedItem as TabItem;if(t!=null)MoveNav(t);}));
  window.Loaded+=(s,e)=>{var tab=tabs.SelectedItem as TabItem;if(tab!=null)MoveNav(tab);};
 }
 void MoveNav(TabItem tab){
  tabs.ApplyTemplate();var host=tabs.Template.FindName("NavHost",tabs) as Grid;var highlight=tabs.Template.FindName("SidebarHighlight",tabs) as Border;if(host==null||highlight==null||!tab.IsVisible)return;
  double y=tab.TransformToAncestor(host).Transform(new Point(0,0)).Y;highlight.Width=Math.Max(0,host.ActualWidth-32);highlight.Height=Math.Max(40,tab.ActualHeight);
  double old=Canvas.GetTop(highlight);if(double.IsNaN(old))old=y;highlight.BeginAnimation(Canvas.TopProperty,new DoubleAnimation(old,y,TimeSpan.FromMilliseconds(200)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
 }
 static T FindVisual<T>(DependencyObject p)where T:DependencyObject{for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++){var c=VisualTreeHelper.GetChild(p,i);if(c is T)return (T)c;var found=FindVisual<T>(c);if(found!=null)return found;}return null;}
}}
