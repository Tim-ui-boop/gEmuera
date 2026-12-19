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
 bool adaptiveEnabled=true;
''' + section('FirstWindow.ModernLayout','internal static bool ReadBattery(', 'static string BatteryFile') + '''
 bool IsWaitingInputSomething=true;
 bool HasPendingUIWork;
 int QueuedWorkCount;
 bool contentDragActive, contentInertiaActive, pendingScroll, visibleBackgroundAnimation;
''' + section('EmueraContent','bool animationPulse;', 'bool pendingScroll = false;') + '''
 void Tick(double delta,bool hadUiWork=false,int gpu=0,int text=0){
 var content=this; var console=this; var GenericUtils=this;
 var EmueraGpuRenderComponent=new Check{QueuedWorkCount=gpu};
 var EmueraTextRenderComponent=new Check{QueuedWorkCount=text};
''' + section('EmueraMain','bool quiet = console','#endif') + '}\n' + section('EmueraMain','bool ownsIdleMode;', 'Control startupOverlay;') + section('Emuera/Config/Config','private sealed class StrIgnoreCaseComparer','\n\t\t}',) + '\n\t\t}\n' + section('Emuera/Config/Config','static readonly StrIgnoreCaseComparer ignoreCaseComparer','\n\t\t}\n') + '\n}\n' + section('EmueraContent.Canvas','void ReleaseStaleCanvasOverlayRows()', 'void RefreshCanvasOverlayVisibility()') + '''
 Dictionary<int,int> canvasImageOverlayNodes=new(), canvasDivOverlayNodes=new();
 HashSet<int> lineNumbers=new(),canvasRowsWithPositionedNodes=new();
 List<int> images=new(),divs=new();
 void ReleaseCanvasImageOverlays(int n){images.Add(n);canvasImageOverlayNodes.Remove(n);}
 void ReleaseCanvasDivOverlays(int n){divs.Add(n);canvasDivOverlayNodes.Remove(n);}
 static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
 // Frozen pre-optimization traversal from dd96c77, renamed for side-by-side checks.
private static List<KeyValuePair<string, string>> baselineFiles(string dir, string rootdir, string pattern, bool toponly, bool sort)
		{
			StringComparison strComp = StringComparison.OrdinalIgnoreCase;
			List<KeyValuePair<string, string>> retList = new List<KeyValuePair<string, string>>();
			string RelativePath;//相対ディレクトリ名
			if (string.Equals(dir, rootdir, strComp))//現在のパスが検索ルートパスに等しい
				RelativePath = "";
			else
			{
				if (!dir.StartsWith(rootdir, strComp))
					RelativePath = dir;
				else
					RelativePath = dir.Substring(rootdir.Length);//前方が検索ルートパスと一致するならその部分を切り取る
				if (!RelativePath.EndsWith("\\\\") && !RelativePath.EndsWith("/"))
					RelativePath += "/";//末尾が\\又は/で終わるように。後でFile名を直接加算できるようにしておく
			}
			//filepathsは完全パスである
			//参考顺序（v24/snake 同款）：当前目录文件（排序）在前，子目录（排序，递归）在后
			var filepaths = uEmuera.Utils.GetFilePaths(dir, pattern, SearchOption.TopDirectoryOnly);
			if (sort)
				filepaths.Sort(ignoreCaseComparer);
			for (int i = 0; i < filepaths.Count; i++)
				if (Path.GetExtension(filepaths[i]).Length <= 4)//".erb"や".csv"であること。放置すると".erb*"等を拾う。
					retList.Add(new KeyValuePair<string, string>(RelativePath + Path.GetFileName(filepaths[i]), filepaths[i]));
			if (!toponly)
			{//サブフォルダ内の検索
				var dirList = uEmuera.Utils.GetDirectoryPaths(dir);
				if (dirList.Count > 0)
				{
					if (sort)
						dirList.Sort(ignoreCaseComparer);
					for (int i = 0; i < dirList.Count; i++)
						retList.AddRange(baselineFiles(dirList[i], rootdir, pattern, toponly, sort));
				}
			}
			return retList;
		}
 static void Benchmark(string root){
    for(int d=0;d<64;d++){
        string dir=Directory.CreateDirectory(root+$"group{d/8}/scripts/part{d}/").FullName;
        for(int f=0;f<64;f++)File.WriteAllText(Path.Combine(dir,$"s{f}.erb"),"");
    }
    var expected=baselineFiles(root,root,"*.erb",false,true);
    Require(expected.Count==4101,"fixture");
    long Measure(bool optimized){
        long start=GC.GetAllocatedBytesForCurrentThread();
        var files=optimized ? getFiles(root,root,"*.erb",false,true) : baselineFiles(root,root,"*.erb",false,true);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(expected.SequenceEqual(files),"benchmark file order");
        return bytes;
    }
    Measure(true);Measure(false);
    long[] before=new long[9],after=new long[9];
    for(int i=0;i<9;i++){
        if(i%2==0){before[i]=Measure(false);after[i]=Measure(true);}
        else{after[i]=Measure(true);before[i]=Measure(false);}
    }
    Array.Sort(before);Array.Sort(after);
    Console.WriteLine($"4101 files, median allocated bytes: {before[4]} -> {after[4]}");
    Require(after[4]<before[4],"allocation regression");
    Console.WriteLine("PASS identical discovery order and lower median allocations");
 }

''' + section('FirstWindow.ModernLayout','static string CopySaves(', 'void OnGameSearchTextChanged') + '''
''' + section('Panels/OptionWindow','static bool SettingMatches(', 'VBoxContainer CreateGroup(') + '''
''' + section('EmueraContent','static string ReaderLines(', '(string text,string code,long generation,int revision) ReadShortcut(') + '''
 static void Main(){
 Require(CaptionCode(new[]{("Travel","7")},"Travel")=="7" && CaptionCode(new[]{("Travel","9")},"Travel")=="9" && CaptionCode(new[]{("Travel","9"),("Travel","7")},"Travel")==null,"dynamic caption");
 Require(ShortcutAllowed(true,false,1,1,2,2) && !ShortcutAllowed(false,false,1,1,2,2) && !ShortcutAllowed(true,true,1,1,2,2) && !ShortcutAllowed(true,false,1,2,2,2) && !ShortcutAllowed(true,false,1,1,2,3),"stale or bypass");
 Console.WriteLine("PASS dynamic captions, confirmation, bypass and stale generation/revision");
 Require(UniqueCommand(new[]{("Travel","1"), ("Rest","2")},"1")=="Travel" && UniqueCommand(new[]{("Travel","1"),("Discard","1")},"1")==null && UniqueCommand(new[]{("Rest","2")},"1")==null,"active commands");
 Console.WriteLine("PASS unique, ambiguous and missing command binding");
 var originals=new[]{"移動","Rest"};var dictionary=new Dictionary<string,string>{{"移動","Travel"}};
 Require(ReaderLines(originals,"travel",dictionary).Trim()=="移動  →  Travel" && ReaderLines(originals,"travel",null)=="" && originals[0]=="移動","reader isolation");
 dictionary["金{n}"]="Money {n}";
 Require(TranslateReader("金123", dictionary)=="金123  →  Money 123" && TranslateReader("金1 2",dictionary)=="金1 2" && TranslateReader("移動",dictionary)=="移動  →  Travel","template");
 Console.WriteLine("PASS reader translation isolation and case insensitive search");
 var sandbox=Directory.CreateTempSubdirectory().FullName;
 var gameDir=Path.Combine(sandbox,"game");var store=Path.Combine(sandbox,"store");Directory.CreateDirectory(Path.Combine(gameDir,"sav"));
 Require(CopySaves(gameDir,store)==null,"empty");
 File.WriteAllText(Path.Combine(gameDir,"one.sav"),"root");File.WriteAllText(Path.Combine(gameDir,"sav","one.sav"),"sub");File.WriteAllText(Path.Combine(gameDir,"a.erb"),"ignore");
 var copy=CopySaves(gameDir,store);Require(copy!=CopySaves(gameDir,store) && File.ReadAllText(Path.Combine(copy,"sav","one.sav"))=="sub" && File.ReadAllText(Path.Combine(copy,"one.sav"))=="root" && !File.Exists(Path.Combine(copy,"a.erb")),"backup");
 var other=Path.Combine(sandbox,"other","game");Directory.CreateDirectory(other);
 File.WriteAllText(Path.Combine(other,"one.sav"),"different");
 var secondCopy=CopySaves(other,store);
 Require(secondCopy!=null && Path.GetDirectoryName(copy)!=Path.GetDirectoryName(secondCopy),"same-name isolation");
 File.CreateSymbolicLink(Path.Combine(gameDir,"linked.sav"),Path.Combine(other,"one.sav"));
 Directory.CreateSymbolicLink(Path.Combine(other,"sav"),gameDir);
 Require(!File.Exists(Path.Combine(CopySaves(gameDir,store),"linked.sav")) && !Directory.Exists(Path.Combine(CopySaves(other,store),"sav")),"linked saves");
 Require(File.ReadAllText(Path.Combine(gameDir,"one.sav"))=="root","unchanged");
 Require(ReaderPair(" Rest = 1=2 ",out var caption,out var command) && caption=="Rest" && command=="1=2" && !ReaderPair("bad",out _,out _),"shortcut");
 File.WriteAllText(Path.Combine(gameDir,"one.sav"),"new");
 var safety=RestoreSnapshot(gameDir,store,copy);
 Require(File.ReadAllText(Path.Combine(safety,"one.sav"))=="new" && File.ReadAllText(Path.Combine(gameDir,"one.sav"))=="root","restore");
 try {RestoreSnapshot(gameDir,store,secondCopy);throw new Exception("foreign accepted");} catch(IOException){}
 Require(!CoverSize(8192,8192) && CoverSize(640,480) && !CoverSize(0,5),"cover bounds");
 Console.WriteLine("PASS restore, safety snapshot, foreign rejection and cover bounds");
 Console.WriteLine("PASS isolated backups, symlink exclusions and shortcut parsing");
 Require(SettingMatches("Font Size"," SIZE ") && SettingMatches("表示倍率","倍率") && !SettingMatches("Input","volume"),"settings search");
 var namesFile=Path.Combine(Environment.CurrentDirectory,"names.json");
 SaveAlias(namesFile,"A","Original","  新 title  ");SaveAlias(namesFile,"B","Original","Second");
 Require(LoadAliases(namesFile)["A"]=="新 title" && LoadAliases(namesFile)["B"]=="Second","reload names");
 SaveAlias(namesFile,"A","Original"," ");Require(!LoadAliases(namesFile).ContainsKey("A") && LoadAliases(namesFile)["B"]=="Second","reset isolated");
 Console.WriteLine("PASS settings search, persistent aliases and isolated reset");
 Require(CompareLibrary("Alpha","beta","x","y",false)<0 && CompareLibrary("Alpha","beta","x","y",true)>0 && CompareLibrary("A","a","1","2",true)<0,"library sort");
 Require(LibraryMatch("Alias Original","root","alias",false,false),"alias");
 var file=Path.Combine(Environment.CurrentDirectory,"prefs.json");
 Require(ReadBattery(file,"A"),"default");WriteBattery(file,"A",false);
 Require(!ReadBattery(file,"A/") && ReadBattery(file,"B"),"persist and isolate");
 WriteBattery(file,"B",false);WriteBattery(file,"A",true);
 Require(ReadBattery(file,"A") && !ReadBattery(file,"B"),"restore independently");
 var off=new Check{adaptiveEnabled=false};off.Tick(4);Require(!OS.LowProcessorUsageMode,"bypass");
 Require(!AllowAdaptive(file,"A",true) && AllowAdaptive(file,"A",false),"one launch only");
 Console.WriteLine("PASS per-game persistence, isolation, bypass and normal relaunch");
 var history=new List<string>();for(int n=0;n<16;n++) PromoteRecent(history,n.ToString());PromoteRecent(history,"7");
 Require(history.Count==12 && history[0]=="7" && history[1]=="15" && history.Distinct().Count()==12 && !history.Contains("3"),"recent");
 Console.WriteLine("PASS recent order, capacity and deduplication");
 Require(LibraryMatch("Era", "/JP/TW", "era", false, false),"title search");
 Require(!LibraryMatch("Era", "/JP/TW", "", true, false),"exclude unmarked");
 Require(LibraryMatch("Era", "/JP/TW", "tw", true, true),"favorite path search");
 Require(!LibraryMatch("Era", "/JP/TW", "other", true, true),"combine filters");
  var c=new Check(); c.Tick(1.49);Require(!OS.LowProcessorUsageMode,"early");c.Tick(.02);Require(OS.LowProcessorUsageMode,"idle");
 c._Input(new InputEvent());Require(!OS.LowProcessorUsageMode,"touch");c.Tick(1);Require(!OS.LowProcessorUsageMode,"reset");
 foreach(var work in new Action[]{()=>c.Tick(.1,true),()=>c.Tick(.1,gpu:1),()=>c.Tick(.1,text:1),()=>{c.HasPendingUIWork=true;c.Tick(.1);c.HasPendingUIWork=false;},()=>{c.IsWaitingInputSomething=false;c.Tick(.1);c.IsWaitingInputSomething=true;}}){c.Tick(1.5);Require(OS.LowProcessorUsageMode,"rearm");work();Require(!OS.LowProcessorUsageMode,"busy");}
 foreach(var (x,y,visible) in new[]{(-11,5,false),(-10,5,false),(100,5,false),(5,100,false),(5,-10,false),(-9,5,true),(99,99,true),(5,5,true)}){
    c._Input(new InputEvent());
    for(int frame=0;frame<120;frame++){
        c.NotifyAnimationBounds(x,y,10,10,0,0,100,100);
        c.Tick(1.0/60);
        if(visible)Require(!OS.LowProcessorUsageMode,"visible animation throttled");
    }
    Require(OS.LowProcessorUsageMode!=visible,"viewport edge");
    c.NotifyAnimationBounds(0,0,1,1,0,0,100,100);c.Tick(.01);
    Require(!OS.LowProcessorUsageMode,"reentry");
    c.NotifyAnimationBounds(100,0,10,10,0,0,100,100);c.Tick(1.51);
    Require(OS.LowProcessorUsageMode,"offscreen recovery");
 }
 Console.WriteLine("PASS viewport edges, offscreen idle, partial visibility, reentry and recovery");
 foreach(string motion in new[]{"drag","inertia","scroll","background","sprite"}){
    c.Tick(2);Require(OS.LowProcessorUsageMode,"idle before motion");
    c.contentDragActive=motion=="drag";c.contentInertiaActive=motion=="inertia";
    c.pendingScroll=motion=="scroll";c.visibleBackgroundAnimation=motion=="background";
    for(int frame=0;frame<240;frame++){
        if(motion=="sprite" && frame%3==0)c.NotifyAnimationMotion();
        c.Tick(1.0/60);Require(!OS.LowProcessorUsageMode,motion+" interrupted");
    }
    c.contentDragActive=c.contentInertiaActive=c.pendingScroll=c.visibleBackgroundAnimation=false;
    c.Tick(1.4);Require(!OS.LowProcessorUsageMode,motion+" early idle");
    c.Tick(.11);Require(OS.LowProcessorUsageMode,motion+" idle missing");c._Input(new InputEvent());
 }
 Console.WriteLine("PASS 240 frames each: drag, inertia, pending scroll, background, sprite; idle recovery");
 OS.LowProcessorUsageMode=true;c.Tick(2);c._Input(new InputEvent());Require(OS.LowProcessorUsageMode,"external ownership");
 Console.WriteLine("PASS idle, touch, timer reset, queues, interpreter, external ownership");
 Require(LibraryMatch("Era", "/JP/TW", "era", false, false),"title search");
 Require(!LibraryMatch("Era", "/JP/TW", "", true, false),"exclude unmarked");
 Require(LibraryMatch("Era", "/JP/TW", "tw", true, true),"favorite path search");
 Require(!LibraryMatch("Era", "/JP/TW", "other", true, true),"combine filters");
 Console.WriteLine("PASS library and favorites search");
 string root=Directory.CreateTempSubdirectory().FullName+"/";
 try{
 foreach(string f in new[]{"z.erb","A.erb","b/z.erb","A/d.erb","A/#nested/n.erb","bad.erbx"}){Directory.CreateDirectory(Path.GetDirectoryName(root+f));File.WriteAllText(root+f,"");}
 void Order(bool top,bool sort,string expected){var list=getFiles(root,root,"*.erb*",top,sort);Require(string.Join(",",list.Select(x=>x.Key))==expected && list.All(x=>x.Value==root+x.Key),"order");}
 Order(false,true,"A.erb,z.erb,A/d.erb,A/#nested/n.erb,b/z.erb");Order(false,false,"z.erb,A.erb,b/z.erb,A/d.erb,A/#nested/n.erb");Order(true,true,"A.erb,z.erb");
 Console.WriteLine("PASS recursive sorted, unsorted, top only, extension filter and full paths");
 Benchmark(root);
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
