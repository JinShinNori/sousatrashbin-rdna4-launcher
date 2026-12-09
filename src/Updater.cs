using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace LarpDashboard {
public sealed class Release {
 public string Tag,Name,Page,Notes,AssetName,AssetUrl,Digest,ExeHash;public DateTime Published;public long Size;public bool Experimental;
}
public static class Updates {
 public const string Page="https://github.com/SousaTrashBin/larp/releases";
 public static string Hash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 internal static WebClient Client(){ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;var client=new WebClient();client.Headers[HttpRequestHeader.UserAgent]="SousaTrashBin-AMD-Unofficial-Launcher/2.0";client.Headers[HttpRequestHeader.Accept]="application/vnd.github+json";return client;}
 public static bool SafeDownloadUrl(string value){Uri u;return Uri.TryCreate(value,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase)&&u.AbsolutePath.StartsWith("/SousaTrashBin/larp/releases/download/",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty(u.UserInfo);}
 public static List<Release> Parse(string json){
  var all=(object[])new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.DeserializeObject(json);var releases=new List<Release>();
  foreach(Dictionary<string,object> item in all){
   if((bool)item["draft"])continue;var r=new Release{Tag=(string)item["tag_name"],Name=(string)item["name"],Page=(string)item["html_url"],Notes=item["body"] as string??"",Experimental=(bool)item["prerelease"],Published=DateTime.Parse((string)item["published_at"],null,System.Globalization.DateTimeStyles.AdjustToUniversal)};
   var assets=((object[])item["assets"]).Cast<Dictionary<string,object>>().Where(asset=>Regex.IsMatch((string)asset["name"],@"windows.*UPDATE\.zip$",RegexOptions.IgnoreCase)).ToArray();
   if(assets.Length==0)assets=((object[])item["assets"]).Cast<Dictionary<string,object>>().Where(asset=>Regex.IsMatch((string)asset["name"],@"windows.*FULL\.zip$",RegexOptions.IgnoreCase)).ToArray();
   if(assets.Length!=1)continue;var a=assets[0];r.AssetName=(string)a["name"];r.AssetUrl=(string)a["browser_download_url"];r.Digest=a.ContainsKey("digest")?a["digest"] as string:null;r.Size=Convert.ToInt64(a["size"]);
   var m=Regex.Match(r.Notes,@"bin[\\/]+larp\.exe[^\r\n]{0,100}?([0-9A-Fa-f]{64})",RegexOptions.IgnoreCase);if(m.Success)r.ExeHash=m.Groups[1].Value.ToLowerInvariant();
   if(SafeDownloadUrl(r.AssetUrl))releases.Add(r);
  }return releases.OrderByDescending(r=>r.Published).ToList();
 }
 // GitHub's API allows 60 calls an hour per internet connection and answers 403 after that (shared Wi-Fi, VPNs).
 // So: remember the last good answer, and when the API refuses, read the public releases feed instead (no such limit).
 static string CachePath{get{string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SousaTrashBIN RDNA4 AMD");Directory.CreateDirectory(d);return Path.Combine(d,"releases-cache.json");}}
 public static async Task<List<Release>> Fetch(){
  WebException limited=null;
  try{string json;using(var client=Client())json=await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/SousaTrashBin/larp/releases?per_page=30"));var list=Parse(json);try{File.WriteAllText(CachePath,json);}catch{}return list;}
  catch(WebException e){var resp=e.Response as HttpWebResponse;if(resp==null||((int)resp.StatusCode!=403&&(int)resp.StatusCode!=429))throw;limited=e;}
  List<Release> feed=null;try{feed=await FetchFromFeed();}catch{}
  if(feed!=null&&feed.Count>0){MergeCached(feed);return feed;}
  if(File.Exists(CachePath))return Parse(File.ReadAllText(CachePath));
  throw new Exception("GitHub is limiting update checks from your internet connection right now (too many checks in the last hour). Wait a bit and try again, or download from "+Page);
 }
 static async Task<List<Release>> FetchFromFeed(){
  var list=new List<Release>();string atom;
  using(var c=new WebClient()){c.Headers[HttpRequestHeader.UserAgent]="SousaTrashBin-AMD-Unofficial-Launcher/2.0";atom=await c.DownloadStringTaskAsync(new Uri(Page+".atom"));}
  XNamespace ns="http://www.w3.org/2005/Atom";
  foreach(var entry in XDocument.Parse(atom).Root.Elements(ns+"entry").Take(10)){
   var link=entry.Elements(ns+"link").Select(l=>(string)l.Attribute("href")).FirstOrDefault()??"";string tag=Uri.UnescapeDataString(link.Substring(link.LastIndexOf('/')+1));if(tag.Length==0)continue;
   string html;using(var c=new WebClient()){c.Headers[HttpRequestHeader.UserAgent]="SousaTrashBin-AMD-Unofficial-Launcher/2.0";html=await c.DownloadStringTaskAsync(new Uri(Page+"/expanded_assets/"+Uri.EscapeDataString(tag)));}
   var hrefs=Regex.Matches(html,"href=\"(/SousaTrashBin/larp/releases/download/[^\"]+)\"").Cast<Match>().Select(m=>"https://github.com"+m.Groups[1].Value).Distinct().ToList();
   var asset=hrefs.FirstOrDefault(h=>Regex.IsMatch(h,@"windows.*UPDATE\.zip$",RegexOptions.IgnoreCase))??hrefs.FirstOrDefault(h=>Regex.IsMatch(h,@"windows.*FULL\.zip$",RegexOptions.IgnoreCase));if(asset==null||!SafeDownloadUrl(asset))continue;
   string notes="";var content=entry.Element(ns+"content");if(content!=null)notes=Regex.Replace(System.Net.WebUtility.HtmlDecode(content.Value),"<[^>]+>"," ");
   var r=new Release{Tag=tag,Name=(string)entry.Element(ns+"title")??tag,Page=link,Notes=notes,Experimental=false,Published=DateTime.Parse((string)entry.Element(ns+"updated"),null,System.Globalization.DateTimeStyles.AdjustToUniversal),AssetUrl=asset,AssetName=Uri.UnescapeDataString(asset.Substring(asset.LastIndexOf('/')+1))};
   var m2=Regex.Match(notes,@"larp\.exe[^\r\n]{0,100}?([0-9A-Fa-f]{64})",RegexOptions.IgnoreCase);if(m2.Success)r.ExeHash=m2.Groups[1].Value.ToLowerInvariant();
   list.Add(r);
  }return list.OrderByDescending(r=>r.Published).ToList();
 }
 // Sizes and checksums only come from the API; borrow them from the last good answer when the tag matches.
 static void MergeCached(List<Release> feed){try{if(!File.Exists(CachePath))return;var old=Parse(File.ReadAllText(CachePath));foreach(var r in feed){var o=old.FirstOrDefault(x=>x.Tag==r.Tag&&x.AssetUrl==r.AssetUrl);if(o!=null){r.Size=o.Size;r.Digest=o.Digest;r.Experimental=o.Experimental;if(r.ExeHash==null)r.ExeHash=o.ExeHash;}}}catch{}}
 public static string Installed(string root){string path=Path.Combine(root,"BUILD.txt");return File.Exists(path)?File.ReadLines(path).FirstOrDefault()??"Unknown build":"Unknown build";}
 public static string Compare(string root,Release release){
  string exe=Path.Combine(root,"bin","larp.exe");if(!File.Exists(exe))return "unknown";string hash=Hash(exe);
  if(!string.IsNullOrEmpty(release.ExeHash)&&hash==release.ExeHash)return "current";
  string marker=State(root,"sousa-update-state.xml");
  if(File.Exists(marker)){try{var x=XDocument.Load(marker).Root;if((string)x.Attribute("hash")==hash){if((string)x.Attribute("tag")==release.Tag)return "current";DateTime previous=DateTime.Parse((string)x.Attribute("published"),null,System.Globalization.DateTimeStyles.AdjustToUniversal);if(release.Published>previous)return "update";}}catch{}}
  var ours=Regex.Match(Installed(root),@"v(\d+\.\d+\.\d+)");var theirs=Regex.Match(release.Tag,@"v(\d+\.\d+\.\d+)");
  if(ours.Success&&theirs.Success){int comparison=new Version(ours.Groups[1].Value).CompareTo(new Version(theirs.Groups[1].Value));if(comparison<0)return "update";if(comparison>0)return "ahead";return "modified";}
  return "unknown";
 }
 public static string CompareCatalog(string root,Release latest,IEnumerable<Release> history){
  string exe=Path.Combine(root,"bin","larp.exe");if(!File.Exists(exe))return "unknown";
  string hash=Hash(exe);if(hash==latest.ExeHash)return "current";
  var known=history.FirstOrDefault(r=>!string.IsNullOrEmpty(r.ExeHash)&&r.ExeHash==hash);
  if(known==null){var baseHash=Regex.Match(Installed(root),@"\b[0-9a-fA-F]{64}\b");if(baseHash.Success)known=history.FirstOrDefault(r=>r.ExeHash==baseHash.Value.ToLowerInvariant());}
  if(known!=null&&known.Tag!=latest.Tag)return latest.Published>known.Published?"update":"ahead";
  return Compare(root,latest);
 }
 public static Task<string> Download(string root,Release r,Action<int,string> progress){return DownloadVerified(root,r,progress,SafeDownloadUrl);}
 internal static async Task<string> DownloadVerified(string root,Release r,Action<int,string> progress,Func<string,bool> trusted){
  if(!trusted(r.AssetUrl))throw new Exception("The download URL is outside the selected project's official GitHub releases.");
  if(r.Digest==null||!Regex.IsMatch(r.Digest,@"^sha256:[0-9a-fA-F]{64}$"))throw new Exception("Can't verify this download right now (GitHub is limiting update checks from your connection, or the release has no checksum). Try again in about an hour, or download it from the release page.");
  string folder=Inside(root,Home+"/Downloads");Directory.CreateDirectory(folder);
  string safe=Regex.Replace(r.Tag+"-"+r.AssetName,@"[^a-zA-Z0-9._-]","_");string target=Inside(root,Home+"/Downloads/"+safe+"-UPDATE.zip"),part=Inside(root,Home+"/Downloads/"+safe+"-UPDATE.zip.part");
  using(var client=Client()){client.DownloadProgressChanged+=(s,e)=>progress(e.ProgressPercentage,string.Format("Downloading {0:N1} / {1:N1} MB",e.BytesReceived/1048576.0,Math.Max(0,e.TotalBytesToReceive)/1048576.0));await client.DownloadFileTaskAsync(new Uri(r.AssetUrl),part);}
  if(new FileInfo(part).Length!=r.Size||Hash(part)!=r.Digest.Substring(7).ToLowerInvariant()){File.Delete(part);throw new Exception("Downloaded archive failed size/SHA-256 verification. Nothing was installed.");}
  if(File.Exists(target))File.Delete(target);File.Move(part,target);progress(100,"Download verified. Ready to install.");return target;
 }
 public static void RequireStopped(string root){foreach(var p in Process.GetProcessesByName("larp")){using(p){try{if(string.Equals(p.MainModule.FileName,Path.Combine(root,"bin","larp.exe"),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Close the game before updating.");}catch(InvalidOperationException){throw;}catch{throw new Exception("Cannot verify that Larp is stopped. Close all Larp processes before updating.");}}}}
 public static string Inside(string root,string relative){
  if(string.IsNullOrWhiteSpace(relative)||relative.IndexOf(':')>=0||relative.StartsWith("/")||relative.StartsWith("\\"))throw new Exception("Unsafe archive path.");
  foreach(string component in relative.Replace('\\','/').Split('/')){if(component.Length==0||component=="."||component==".."||component.EndsWith(".")||component.EndsWith(" ")||component.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new Exception("Unsafe archive path component.");}
  string path=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));string prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new Exception("Archive path escapes the installation folder.");
  string current=Path.GetFullPath(root);if(Directory.Exists(current)&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new Exception("Updating through a linked installation folder is unsupported.");
  foreach(string part in path.Substring(prefix.Length).Split(Path.DirectorySeparatorChar)){current=Path.Combine(current,part);if((Directory.Exists(current)||File.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new Exception("Archive target contains a link: "+current);}
  return path;
 }
 static bool Preserve(string relative,string root){
  string p=relative.Replace('\\','/').ToLowerInvariant();string first=p.Split('/')[0];
  if(new[]{"data","cache","mods","logs","saves","profiles","storage","menyoostuff","launcher-backups","launcher-downloads",Home.ToLowerInvariant()}.Contains(first))return true;
  string name=Path.GetFileName(p);
  if(new[]{"game-dir.txt","options.ini","controls.ini","bindings.ini","dashboard.ini","trainer-install-state.xml","sousa-update-state.xml"}.Contains(name))return true;
  if(name.Equals(Path.GetFileName(AssemblyPath()).ToLowerInvariant()))return true;
  if(new[]{"dxgi.dll","dinput8.dll","dsound.dll","winmm.dll","xinput1_4.dll","xinput9_1_0.dll"}.Contains(name)&&File.Exists(Inside(root,relative)))return true;
  if(p.Split('/').Contains("menyoostuff"))return true;
  return p.EndsWith(".ini")&&File.Exists(Inside(root,relative));
 }
 static string AssemblyPath(){return System.Reflection.Assembly.GetExecutingAssembly().Location;}
 // Everything the launcher makes lives in one folder named after the exe: Backups, Downloads, State, Logs.
 public static string Home{get{return Path.GetFileNameWithoutExtension(AssemblyPath());}}
 public static string HomeDir(string root,string sub){string d=Path.Combine(root,Home,sub);Directory.CreateDirectory(d);return d;}
 public static string State(string root,string name){string target=Path.Combine(HomeDir(root,"State"),name);string old=Path.Combine(root,name);if(File.Exists(old)&&!File.Exists(target))File.Move(old,target);return target;}
 static void MoveDir(string from,string to){if(!Directory.Exists(from))return;Directory.CreateDirectory(Path.GetDirectoryName(to));if(!Directory.Exists(to)){Directory.Move(from,to);return;}foreach(var e in Directory.GetFileSystemEntries(from)){string t=Path.Combine(to,Path.GetFileName(e));if(File.Exists(t)||Directory.Exists(t))t+="-"+DateTime.Now.ToString("HHmmssfff");if(Directory.Exists(e))Directory.Move(e,t);else File.Move(e,t);}Directory.Delete(from,false);}
 public static void Tidy(string root){
  try{
   MoveDir(Path.Combine(root,"launcher-backups"),Path.Combine(root,Home,"Backups","older"));
   MoveDir(Path.Combine(root,"launcher-downloads"),Path.Combine(root,Home,"Downloads"));
   var data=Path.Combine(root,"data");if(Directory.Exists(data))foreach(var t in Directory.GetDirectories(data))MoveDir(Path.Combine(t,"launcher-backups"),Path.Combine(root,Home,"Backups","older-"+Path.GetFileName(t)));
   var bin=Path.Combine(root,"bin");if(Directory.Exists(bin)){MoveDir(Path.Combine(bin,"launcher-backups"),Path.Combine(root,Home,"Backups","older-bin"));foreach(var f in Directory.GetFiles(bin,"*.bak")){string d=HomeDir(root,Path.Combine("Backups","older-bin"));string t=Path.Combine(d,Path.GetFileName(f));if(!File.Exists(t))File.Move(f,t);}}
   foreach(var n in new[]{"dashboard.ini","sousa-update-state.xml","trainer-install-state.xml"})State(root,n);
   var log=Path.Combine(root,"logs","dashboard-prewarm.log");var nl=Path.Combine(HomeDir(root,"Logs"),"prewarm.log");if(File.Exists(log)&&!File.Exists(nl))File.Move(log,nl);
  }catch{}
 }
 sealed class CopyPlan {public string Target,Relative;public byte[] Bytes;public bool Existed;}
 public static string Install(string root,Release release,string archive,Action<int,string> progress){
  RequireStopped(root);
  if(release.Digest==null||Hash(archive)!=release.Digest.Substring(7).ToLowerInvariant())throw new Exception("Archive checksum does not match this release.");
  var plan=new List<CopyPlan>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
  using(var zip=ZipFile.OpenRead(archive)){
   var runners=zip.Entries.Where(e=>e.FullName.Replace('\\','/').EndsWith("/bin/larp.exe",StringComparison.OrdinalIgnoreCase)||e.FullName.Equals("bin/larp.exe",StringComparison.OrdinalIgnoreCase)).ToArray();
   if(runners.Length!=1)throw new Exception("The archive must contain exactly one bin/larp.exe.");
   string name=runners[0].FullName.Replace('\\','/');string prefix=name.Substring(0,name.Length-"bin/larp.exe".Length);
   foreach(var entry in zip.Entries){
    string full=entry.FullName.Replace('\\','/');if(full.EndsWith("/"))continue;
    if(!full.StartsWith(prefix,StringComparison.Ordinal))throw new Exception("Unexpected file outside the package root.");string relative=full.Substring(prefix.Length);string target=Inside(root,relative);
    if(!seen.Add(relative))throw new Exception("Duplicate archive target: "+relative);
    if(((entry.ExternalAttributes>>16)&0xF000)==0xA000||(entry.ExternalAttributes&0x400)!=0)throw new Exception("Archive links are unsupported.");
    if(Preserve(relative,root))continue;
    total+=entry.Length;if(entry.Length>512L*1024*1024||total>1024L*1024*1024)throw new Exception("Unexpectedly large update package.");
    byte[] bytes;using(var input=entry.Open())using(var memory=new MemoryStream()){input.CopyTo(memory);bytes=memory.ToArray();}
    if(relative.Equals("bin/launch.ps1",StringComparison.OrdinalIgnoreCase)){
     string oldPath=Path.Combine(root,"bin","launch.ps1");if(File.Exists(oldPath)){
      string script=Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');string old=File.ReadAllText(oldPath);
      string[] keep={"LARP_OWNED","LARP_PIPELINE_WAIT_MS","LARP_DISPLAY_MODE","LARP_PROMPTS","LARP_CONTROLS","LARP_PERF_OVERLAY","LARP_DS_TRIGGERS","LARP_HDR","LARP_MOUSE_SENS","LARP_PRELOAD_THREADS"};
      foreach(string key in keep){var m=Regex.Match(old,@"(?m)^[ \t]*\$env:"+key+@"\s*=\s*'([^']*)'");if(m.Success)script=Config.Env(script,key,m.Groups[1].Value);}
      bytes=new UTF8Encoding(false).GetBytes(script);
     }
    }
    plan.Add(new CopyPlan{Target=target,Relative=relative,Bytes=bytes,Existed=File.Exists(target)});
   }
  }
  if(!plan.Any(p=>p.Relative.Equals("bin/larp.exe",StringComparison.OrdinalIgnoreCase)))throw new Exception("Missing runtime in update plan.");
  string stamp=Regex.Replace(release.Tag,@"[^a-zA-Z0-9._-]","_")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");string backup=Inside(root,Home+"/Backups/update-"+stamp);Directory.CreateDirectory(backup);
  // Finish all backups before replacing any installation file.
  foreach(var item in plan.Where(p=>p.Existed)){string path=Inside(backup,item.Relative);Directory.CreateDirectory(Path.GetDirectoryName(path));File.Copy(item.Target,path,false);}
  File.WriteAllLines(Path.Combine(backup,"restore-files.txt"),plan.Select(p=>(p.Existed?"RESTORE ":"NEW ")+p.Relative));
  var written=new List<CopyPlan>();
  try{
   for(int i=0;i<plan.Count;i++){RequireStopped(root);var item=plan[i];Inside(root,item.Relative);Directory.CreateDirectory(Path.GetDirectoryName(item.Target));written.Add(item);File.WriteAllBytes(item.Target,item.Bytes);progress((i+1)*100/plan.Count,"Installing "+item.Relative);}
   if(!string.IsNullOrEmpty(release.ExeHash)&&Hash(Path.Combine(root,"bin","larp.exe"))!=release.ExeHash)throw new Exception("Installed EXE does not match the release checksum.");
   var state=new XElement("update",new XAttribute("tag",release.Tag),new XAttribute("hash",Hash(Path.Combine(root,"bin","larp.exe"))),new XAttribute("published",release.Published.ToUniversalTime().ToString("o")));
   Config.Write(State(root,"sousa-update-state.xml"),state.ToString());
  }catch(Exception ex){
   var errors=new List<string>();foreach(var item in written.AsEnumerable().Reverse()){try{Inside(root,item.Relative);if(item.Existed)File.Copy(Inside(backup,item.Relative),item.Target,true);else if(File.Exists(item.Target))File.Delete(item.Target);}catch(Exception restore){errors.Add(restore.Message);}}
   throw new Exception("Update failed: "+ex.Message+"\n"+(errors.Count==0?"Previous files were restored.":"Some files could not be restored: "+string.Join("; ",errors))+"\nBackup: "+backup);
  }
  return backup;
 }
 public static List<string> SaveFolders(string root){
  var found=new List<string>();string data=Path.Combine(root,"data");if(!Directory.Exists(data))return found;
  foreach(string title in Directory.GetDirectories(data)){if((File.GetAttributes(title)&FileAttributes.ReparsePoint)!=0)continue;string storage=Path.Combine(title,"storage");if(Directory.Exists(storage)&&(File.GetAttributes(storage)&FileAttributes.ReparsePoint)==0)found.Add(storage);}
  return found.OrderBy(s=>s).ToList();
 }
}
}
