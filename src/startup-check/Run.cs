using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Reflection;using BepInEx;using BepInEx.Bootstrap;using HarmonyLib;
class R{
 static string[] dirs;static List<string> errs=new List<string>();
 static void Main(string[] a){ // game-root libs plugin-dir... 
  dirs=a.Skip(1).ToArray();
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{var n=new AssemblyName(e.Name).Name;foreach(var x in AppDomain.CurrentDomain.GetAssemblies())if(x.GetName().Name==n)return x;foreach(var d in dirs){var p=Path.Combine(d,n+".dll");if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  Go(a);}
 static void Go(string[] a){
  AccessTools.Method(typeof(Paths),"SetExecutablePath").Invoke(null,AccessTools.Method(typeof(Paths),"SetExecutablePath").GetParameters().Select((p,i)=>i==0?(object)Path.Combine(a[0],"NuclearOption.exe"):null).ToArray());
  BepInEx.Logging.Logger.Listeners.Add(new L());
  var all=new SortedDictionary<string,(Type t,string[] deps,string n)>(StringComparer.InvariantCultureIgnoreCase);
  foreach(var d in dirs.Skip(1))foreach(var f in Directory.GetFiles(d,"*.dll")){Type[] ts;Assembly asm;try{asm=Assembly.LoadFrom(f);}catch(Exception e){Console.WriteLine("LOADFAIL "+f+" "+e.Message);continue;}
   try{ts=asm.GetTypes();}catch(ReflectionTypeLoadException e){ts=e.Types.Where(x=>x!=null).ToArray();Console.WriteLine("TYPELOAD "+Path.GetFileName(f)+" "+string.Join(" | ",e.LoaderExceptions.Select(x=>x.Message).Distinct().Take(3)));}
   foreach(var t in ts){try{var m=(BepInPlugin)Attribute.GetCustomAttribute(t,typeof(BepInPlugin),false);if(m==null||t.IsAbstract)continue;var deps=t.GetCustomAttributes(typeof(BepInDependency),false).Cast<BepInDependency>().Select(x=>x.DependencyGUID).ToArray();
     if(all.ContainsKey(m.GUID)){Console.WriteLine("DUPGUID "+m.GUID);continue;}all[m.GUID]=(t,deps,Path.GetFileName(f));}catch(Exception e){Console.WriteLine("ATTR "+t+" "+e.Message);}}}
  var order=new List<string>();var seen=new HashSet<string>();Action<string> V=null;V=g=>{if(!all.ContainsKey(g)||!seen.Add(g))return;foreach(var d in all[g].deps)V(d);order.Add(g);};
  foreach(var g0 in all.Keys.ToList())V(g0);
  foreach(var g in order){var x=all[g];var pi=(PluginInfo)Activator.CreateInstance(typeof(PluginInfo),true);AccessTools.Property(typeof(PluginInfo),"Metadata").SetValue(pi,Attribute.GetCustomAttribute(x.t,typeof(BepInPlugin),false));AccessTools.Property(typeof(PluginInfo),"Location").SetValue(pi,x.t.Assembly.Location);try{AccessTools.Property(typeof(PluginInfo),"Dependencies").SetValue(pi,x.t.GetCustomAttributes(typeof(BepInDependency),false).Cast<BepInDependency>().ToArray());}catch{}Chainloader.PluginInfos[g]=pi;}
  foreach(var g in order){var x=all[g];try{var o=Activator.CreateInstance(x.t,true);AccessTools.Property(typeof(PluginInfo),"Instance").SetValue(Chainloader.PluginInfos[g],o);var aw=AccessTools.Method(x.t,"Awake");L.cur=g;if(aw!=null)aw.Invoke(o,null);Console.WriteLine("OK   "+g);}
   catch(Exception e){while(e is TargetInvocationException&&e.InnerException!=null)e=e.InnerException;Console.WriteLine("FAIL "+g+" :: "+e.ToString().Replace("\n","\n       ").Substring(0,Math.Min(1500,e.ToString().Length)));}}
  Console.WriteLine("=== shared transpiled methods");
  foreach(var m in Harmony.GetAllPatchedMethods().ToList()){var i=Harmony.GetPatchInfo(m);if(i.Transpilers.Count>0)Console.WriteLine("T "+m.DeclaringType+"."+m.Name+" : "+string.Join(", ",i.Transpilers.Select(p=>p.owner+"@"+p.priority)));}
  foreach(var m in Harmony.GetAllPatchedMethods().ToList()){var i=Harmony.GetPatchInfo(m);var pf=i.Prefixes.Where(p=>p.PatchMethod.ReturnType==typeof(bool)).Select(p=>p.owner).Distinct().ToList();if(pf.Count>1)Console.WriteLine("B "+m.DeclaringType+"."+m.Name+" : "+string.Join(", ",pf));}
  Environment.Exit(0);}
 class L:BepInEx.Logging.ILogListener{public static string cur;public void LogEvent(object s,BepInEx.Logging.LogEventArgs e){if((e.Level&(BepInEx.Logging.LogLevel.Error|BepInEx.Logging.LogLevel.Warning|BepInEx.Logging.LogLevel.Fatal))!=0)Console.WriteLine("  LOG["+cur+"] "+e.Level+" "+(""+e.Data).Split('\n')[0]);}public void Dispose(){}}
}
