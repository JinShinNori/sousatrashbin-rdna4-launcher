using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LarpDashboard {
public static class UltimateSetting {
 public const string Id="9PN4LLBR8RCH";
 const string Assignment=@"(?m)^[ \t]*\$env:LARP_OWNED[ \t]*=.*$";
 const string Literal=@"(?m)^[ \t]*\$env:LARP_OWNED[ \t]*=[ \t]*(['""])([^'""\r\n]*)\1[ \t]*\r?$";
 public static bool Editable(string script){return !Regex.IsMatch(script,Assignment)||Regex.IsMatch(script,Literal);}
 public static bool Enabled(string script){var m=Regex.Matches(script,Literal);return m.Count>0&&m[m.Count-1].Groups[2].Value.Split(',').Any(s=>s.Trim().Equals(Id,StringComparison.OrdinalIgnoreCase));}
 public static string Set(string script,bool on){
  if(!Editable(script))throw new Exception("LARP_OWNED uses a computed expression. Edit that expression manually; it was left unchanged.");
  var matches=Regex.Matches(script,Literal);string value=matches.Count>0?matches[matches.Count-1].Groups[2].Value:"";
  var ids=value.Split(',').Select(s=>s.Trim()).Where(s=>s.Length>0&&!s.Equals(Id,StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  if(ids.Any(s=>!Regex.IsMatch(s,@"^[A-Za-z0-9]+$")))throw new Exception("Existing add-on IDs could not be safely parsed; LARP_OWNED was left unchanged.");if(on)ids.Add(Id);
  script=Regex.Replace(script,Literal+@"\n?","");return ids.Count==0?script:Config.Env(script,"LARP_OWNED",string.Join(",",ids));
 }
 public static void Test(){
  string baseScript="Get-ChildItem env:LARP_* | ForEach-Object { Remove-Item $_ }\r\n$env:LARP_TRAINER = '1'\r\n";
  string enabled=Set(baseScript,true);if(!Enabled(enabled)||enabled.IndexOf("LARP_OWNED")<enabled.IndexOf("LARP_TRAINER"))throw new Exception("Ultimate enable failed");
  if(Enabled(Set(enabled,false))||Set(enabled,false).Contains("$env:LARP_OWNED"))throw new Exception("Ultimate disable failed");
  string others=baseScript+"$env:LARP_OWNED = 'OTHER123,9PN4LLBR8RCH'\r\n";string off=Set(others,false);if(!off.Contains("OTHER123")||Enabled(off))throw new Exception("Other add-on ID was lost");if(!Set(off,true).Contains("OTHER123,"))throw new Exception("Other add-on ID not retained when enabling");
 }
}
partial class Launcher {
 CheckBox ultimate;bool ultimateInitial;
 void AddUltimateOption(StackPanel parent){
  string script=File.ReadAllText(Path.Combine(root,"bin","launch.ps1"));ultimateInitial=UltimateSetting.Enabled(script);
  ultimate=new CheckBox{Content="Enable Ultimate Edition",IsChecked=ultimateInitial,IsEnabled=UltimateSetting.Editable(script),FontSize=14,Margin=new Thickness(0,0,0,7)};
  parent.Children.Add(ultimate);parent.Children.Add(new TextBlock{Text="Applies on the next launch. Use Save changes on Home, or PLAY during first-session setup.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),FontSize=14,Margin=new Thickness(0,0,0,18)});
 }
 bool UltimateChanged {get{return ultimate!=null&&ultimate.IsEnabled&&ultimate.IsChecked==true!=ultimateInitial;}}
 void SaveFirstRunUltimate(){if(!UltimateChanged)return;string path=Path.Combine(root,"bin","launch.ps1");Config.Write(path,UltimateSetting.Set(File.ReadAllText(path),ultimate.IsChecked==true));ultimateInitial=ultimate.IsChecked==true;}
}
}
