using System;
using System.Text.RegularExpressions;

namespace LarpDashboard {
// Parses actual Larp prewarm output. Totals can grow while its catalog is queued.
public sealed class WarmProgress {
 public string Stage="Preparing warm-up", Detail="Waiting for runtime output…", LastLine="";
 public long Done,Total; public bool HasTotal,Finished,NoCatalog,ShaderSummary; private bool PipelineStarted;
 public void Begin(bool scan){Stage=scan?"Scanning / translating shaders":"Preparing pipelines";Detail=scan?"Larp does not report a live shader total; waiting for its summary.":"Waiting for the recorded pipeline catalog…";}
 public void Accept(string raw){
  string line=Regex.Replace(raw,@"\x1B\[[0-?]*[ -/]*[@-~]","").Trim(); if(line.Length==0)return;
  LastLine=line;
  var live=Regex.Match(line,@"prewarm:\s*(\d+)/(\d+)\s+pipelines\s*\((\d+) compiled,\s*(\d+) cached,\s*(\d+) waiting\)");
  if(live.Success){
   PipelineStarted=true;Done=long.Parse(live.Groups[1].Value);Total=long.Parse(live.Groups[2].Value);HasTotal=Total>0;
   Stage="Warming pipelines";Detail=string.Format("{0:N0} / {1:N0} processed · {2} compiled · {3} cached · {4} waiting",Done,Total,live.Groups[3].Value,live.Groups[4].Value,live.Groups[5].Value);return;
  }
  var shaders=Regex.Match(line,@"shaders\s+(\d+) unique containers\s*\((\d+) cached,\s*(\d+) translated,\s*(\d+) skipped\)");
  if(shaders.Success){ShaderSummary=true;if(PipelineStarted)return;Stage="Preparing pipelines";Detail=string.Format("Shaders: {0} found · {1} cached · {2} translated · {3} skipped",shaders.Groups[1].Value,shaders.Groups[2].Value,shaders.Groups[3].Value,shaders.Groups[4].Value);HasTotal=false;return;}
  if(Regex.IsMatch(line,@"pipelines\s+0 listed:")){PipelineStarted=true;NoCatalog=true;HasTotal=false;Done=Total=0;Stage="No recorded pipelines";Detail="Run the game into the world once, then warm its recorded catalog.";return;}
  var summary=Regex.Match(line,@"pipelines\s+(\d+) listed:\s*(\d+) compiled,\s*(\d+) cached,\s*(\d+) skipped");
  if(summary.Success){PipelineStarted=true;Stage="Finishing cache writes";Total=long.Parse(summary.Groups[1].Value);Done=Total;HasTotal=Total>0;Detail=string.Format("{0} listed · {1} compiled · {2} cached · {3} skipped",summary.Groups[1].Value,summary.Groups[2].Value,summary.Groups[3].Value,summary.Groups[4].Value);}
 }
 public double Percent {get{return HasTotal&&Total>0?Math.Min(100.0,Math.Max(0.0,100.0*Done/Total)):0;}}
 public void End(int code){Finished=true;if(code!=0){Stage="Warm-up failed (exit "+code+")";Detail="See the latest output below or open dashboard-prewarm.log.";}else if(NoCatalog){Stage=ShaderSummary?"Shader scan finished · no pipeline catalog":"No pipelines to warm";}else{Stage="Warm-up finished";if(!HasTotal)Detail="Runtime finished successfully; it did not report a pipeline total.";}}
 public static void Test(){
  var p=new WarmProgress();p.Begin(true);if(p.HasTotal)throw new Exception("Invented shader total");
  p.Accept("shaders        120 unique containers (100 cached, 18 translated, 2 skipped) in 4.0s");if(!p.ShaderSummary||p.HasTotal)throw new Exception("Shader summary parse failed");
  p.Accept("prewarm: 25/100 pipelines (5 compiled, 20 cached, 75 waiting)");if(p.Percent!=25||p.Total!=100)throw new Exception("Pipeline progress parse failed");
  p.Accept("shaders        120 unique containers (100 cached, 18 translated, 2 skipped)");if(p.Percent!=25)throw new Exception("Late stdout shader summary reset pipeline progress");
  p.Accept("prewarm: 50/200 pipelines (20 compiled, 30 cached, 150 waiting)");if(p.Percent!=25||p.Total!=200)throw new Exception("Changing total parse failed");
  p.Accept("pipelines      200 listed: 60 compiled, 138 cached, 2 skipped in 5.0s");p.End(0);if(!p.Finished||p.Percent!=100)throw new Exception("Completion parse failed");
  p=new WarmProgress();p.Accept("pipelines      0 listed: catalog does not exist yet.");p.End(0);if(p.HasTotal||p.Percent!=0||!p.NoCatalog)throw new Exception("Empty catalog incorrectly completed");
  p=new WarmProgress();p.Accept("prewarm: 25/100 pipelines (5 compiled, 20 cached, 75 waiting)");p.End(1);if(p.Percent!=25||!p.Stage.Contains("failed"))throw new Exception("Failure incorrectly completed");
 }
}
}
