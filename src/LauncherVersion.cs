using System;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LarpDashboard {
// Header pill: "Launcher v2.0.2 • Latest v2.0.2" plus a check button. Turns into a download link when a newer launcher is out.
partial class Launcher {
 public const string LauncherVersion="2.0.2";
 const string LauncherRepo="JinShinNori/sousatrashbin-rdna4-launcher";
 string launcherUpdateUrl;bool launcherChecking;
 void SetupLauncherVersion(){
  var check=window.FindName("VersionCheck") as Button;if(check==null)return;
  check.Click+=(s,e)=>{if(launcherUpdateUrl!=null)Process.Start(launcherUpdateUrl);else CheckLauncherVersion(true);};
  PaintVersion("Launcher v"+LauncherVersion,Color.FromRgb(201,166,255),"Check for updates",null);
  CheckLauncherVersion(false);
 }
 void PaintVersion(string text,Color dot,string button,string tip){
  var t=window.FindName("VersionText") as TextBlock;var d=window.FindName("VersionDot") as Ellipse;var b=window.FindName("VersionCheck") as Button;var pill=window.FindName("VersionPill") as Border;if(t==null)return;
  t.Text=text;d.Fill=new SolidColorBrush(dot);b.Content=button;pill.ToolTip=tip;
  pill.BorderBrush=new SolidColorBrush(Color.FromArgb(120,dot.R,dot.G,dot.B));pill.Background=new SolidColorBrush(Color.FromArgb(40,dot.R,dot.G,dot.B));
 }
 void CheckLauncherVersion(bool manual){
  if(launcherChecking)return;launcherChecking=true;
  PaintVersion("Launcher v"+LauncherVersion+"  •  checking…",Color.FromRgb(201,166,255),"Checking…",null);
  Task.Run(()=>LatestLauncherTag()).ContinueWith(t=>{string latest=t.Status==TaskStatus.RanToCompletion?t.Result:null;window.Dispatcher.BeginInvoke(new Action(()=>{try{ShowLauncherVersion(latest,manual);}catch{}}));});
 }
 void ShowLauncherVersion(string latest,bool manual){
  launcherChecking=false;string page="https://github.com/"+LauncherRepo+"/releases/latest";
  if(latest==null){PaintVersion("Launcher v"+LauncherVersion+"  •  couldn't check",Color.FromRgb(200,190,215),"Try again","No internet, or GitHub is busy. Your launcher still works.");if(manual)status.Text="Couldn't reach GitHub to check for a newer launcher.";return;}
  Version mine=new Version(LauncherVersion),theirs;
  if(!Version.TryParse(latest,out theirs)||theirs<=mine){launcherUpdateUrl=null;PaintVersion("Launcher v"+LauncherVersion+"  •  Latest v"+latest,Color.FromRgb(74,222,128),"Check for updates","You have the newest launcher.");if(manual)status.Text="You have the newest launcher (v"+LauncherVersion+").";return;}
  launcherUpdateUrl=page;
  PaintVersion("Launcher v"+LauncherVersion+"  •  Latest v"+latest,Color.FromRgb(255,140,90),"\u2B07 Get v"+latest,"A newer launcher is out. Click to open the download page, then replace this exe with the new one.");
  status.Text="Launcher v"+latest+" is available - click \"Get v"+latest+"\" at the top.";
 }
 static async Task<string> LatestLauncherTag(){
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  using(var c=new WebClient()){
   c.Headers[HttpRequestHeader.UserAgent]="SousaTrashBin-AMD-Unofficial-Launcher/"+LauncherVersion;
   string text;
   try{c.Headers[HttpRequestHeader.Accept]="application/vnd.github+json";text=await c.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/"+LauncherRepo+"/releases/latest"));var m=Regex.Match(text,"\"tag_name\"\\s*:\\s*\"launcher-v([0-9.]+)\"");if(m.Success)return m.Groups[1].Value;}catch(WebException){}
   // API limited (403): the public feed has no limit; newest entry first
   c.Headers.Remove(HttpRequestHeader.Accept);text=await c.DownloadStringTaskAsync(new Uri("https://github.com/"+LauncherRepo+"/releases.atom"));
   var f=Regex.Match(text,"releases/tag/launcher-v([0-9.]+)");return f.Success?f.Groups[1].Value:null;
  }
 }
}
}
