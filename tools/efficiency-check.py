# Compile production C# bodies with isolated host boundaries, not a translated model.
from pathlib import Path
import tempfile, subprocess

def section(file,start,end):
    text=Path('scripts/'+file+'.cs').read_text()
    i=text.index(start)
    return text[i:text.index(end,i)]

code='''using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
class Host { public virtual void _Input(InputEvent e){} }
class InputEvent {}
class OS { public static bool LowProcessorUsageMode; }
class uEmuera { public class Utils {
 public static List<string> GetFilePaths(string dir,string pattern,SearchOption option) => Directory.GetFiles(dir,pattern,option).OrderByDescending(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
 public static List<string> GetDirectoryPaths(string dir) => Directory.GetDirectories(dir).OrderByDescending(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
}}
class Check:Host {
 bool IsWaitingInputSomething=true;
 bool HasPendingUIWork;
 int QueuedWorkCount;
 void Tick(double delta,bool hadUiWork=false,int gpu=0,int text=0){
 var console=this; var GenericUtils=this;
 var EmueraGpuRenderComponent=new Check{QueuedWorkCount=gpu};
 var EmueraTextRenderComponent=new Check{QueuedWorkCount=text};
''' + section('EmueraMain','bool quiet = console','#endif') + '}\n' + section('EmueraMain','bool ownsIdleMode;', 'Control startupOverlay;') + section('Emuera/Config/Config','private sealed class StrIgnoreCaseComparer','\n\t\t}',) + '\n\t\t}\n' + section('Emuera/Config/Config','static readonly StrIgnoreCaseComparer ignoreCaseComparer','\n\t\t}\n') + '\n}\n' + section('EmueraContent.Canvas','void ReleaseStaleCanvasOverlayRows()', 'void RefreshCanvasOverlayVisibility()') + '''
 Dictionary<int,int> canvasImageOverlayNodes=new(), canvasDivOverlayNodes=new();
 HashSet<int> lineNumbers=new(),canvasRowsWithPositionedNodes=new();
 List<int> images=new(),divs=new();
 void ReleaseCanvasImageOverlays(int n){images.Add(n);canvasImageOverlayNodes.Remove(n);}
 void ReleaseCanvasDivOverlays(int n){divs.Add(n);canvasDivOverlayNodes.Remove(n);}
 static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
 static void Main(){
 var c=new Check(); c.Tick(1.49);Require(!OS.LowProcessorUsageMode,"early");c.Tick(.02);Require(OS.LowProcessorUsageMode,"idle");
 c._Input(new InputEvent());Require(!OS.LowProcessorUsageMode,"touch");c.Tick(1);Require(!OS.LowProcessorUsageMode,"reset");
 foreach(var work in new Action[]{()=>c.Tick(.1,true),()=>c.Tick(.1,gpu:1),()=>c.Tick(.1,text:1),()=>{c.HasPendingUIWork=true;c.Tick(.1);c.HasPendingUIWork=false;},()=>{c.IsWaitingInputSomething=false;c.Tick(.1);c.IsWaitingInputSomething=true;}}){c.Tick(1.5);Require(OS.LowProcessorUsageMode,"rearm");work();Require(!OS.LowProcessorUsageMode,"busy");}
 OS.LowProcessorUsageMode=true;c.Tick(2);c._Input(new InputEvent());Require(OS.LowProcessorUsageMode,"external ownership");
 Console.WriteLine("PASS idle, touch, timer reset, queues, interpreter, external ownership");
 string root=Directory.CreateTempSubdirectory().FullName+"/";
 try{
 foreach(string f in new[]{"z.erb","A.erb","b/z.erb","A/d.erb","A/#nested/n.erb","bad.erbx"}){Directory.CreateDirectory(Path.GetDirectoryName(root+f));File.WriteAllText(root+f,"");}
 void Order(bool top,bool sort,string expected){var list=getFiles(root,root,"*.erb*",top,sort);Require(string.Join(",",list.Select(x=>x.Key))==expected && list.All(x=>x.Value==root+x.Key),"order");}
 Order(false,true,"A.erb,z.erb,A/d.erb,A/#nested/n.erb,b/z.erb");Order(false,false,"z.erb,A.erb,b/z.erb,A/d.erb,A/#nested/n.erb");Order(true,true,"A.erb,z.erb");
 Console.WriteLine("PASS recursive sorted, unsorted, top only, extension filter and full paths");
 }finally{Directory.Delete(root,true);}
 for(int mask=0;mask<4096;mask++){
 var t=new Check();var expected=new HashSet<int>();
 for(int i=0;i<4;i++){if((mask&(1<<i))!=0)t.canvasImageOverlayNodes[i]=i;if((mask&(16<<i))!=0)t.canvasDivOverlayNodes[i]=i;if((mask&(256<<i))!=0)t.lineNumbers.Add(i);if((mask&(17<<i))!=0){t.canvasRowsWithPositionedNodes.Add(i);if(!t.lineNumbers.Contains(i))expected.Add(i);}}
 t.ReleaseStaleCanvasOverlayRows();t.ReleaseStaleCanvasOverlayRows();
 Require(t.images.Count==expected.Count && expected.SetEquals(t.images) && t.images.SequenceEqual(t.divs) && !t.canvasRowsWithPositionedNodes.Overlaps(expected),"overlay "+mask);
 }Console.WriteLine("PASS 4096 overlay combinations including repeated cleanup");
 }}'''
with tempfile.TemporaryDirectory() as tmp:
    Path(tmp,'check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
    Path(tmp,'Program.cs').write_text(code)
    subprocess.run(['dotnet','run','--configuration','Release'],cwd=tmp,check=True)
