using System;using System.IO;using System.Linq;using System.Collections.Generic;using Mono.Cecil;using Mono.Cecil.Cil;
class P{static void Main(string[] a){
 var r=new DefaultAssemblyResolver();foreach(var d in a[0].Split(':'))r.AddSearchDirectory(d);
 var rp=new ReaderParameters{AssemblyResolver=r};
 for(int i=1;i<a.Length;i++){var f=a[i];Console.WriteLine("\n##### "+Path.GetFileName(f));
 try{using var m=ModuleDefinition.ReadModule(f,rp);
  Console.WriteLine("asm "+m.Assembly.Name+" refs "+string.Join(",",m.AssemblyReferences.Select(x=>x.Name)));
  Console.WriteLine("res "+string.Join("; ",m.Resources.Select(x=>x.Name+(x is EmbeddedResource e?"":"?"))));
  var types=m.GetTypes().ToList();Console.WriteLine("types "+types.Count);
  foreach(var t in types){foreach(var c in t.CustomAttributes.Where(c=>c.AttributeType.Namespace.StartsWith("BepInEx")))Console.WriteLine("  "+t.FullName+" "+c.AttributeType.Name+"("+string.Join(", ",c.ConstructorArguments.Select(x=>x.Value is CustomAttributeArgument[] z?string.Join("|",z.Select(q=>q.Value)):x.Value))+")");}
  var bad=new HashSet<string>();
  foreach(var t in m.GetTypeReferences()){try{if(t.Resolve()==null)bad.Add("TYPE "+t.FullName+" @"+t.Scope);}catch(Exception e){bad.Add("ASM "+t.Scope+" "+e.GetType().Name);}}
  foreach(var x in m.GetMemberReferences()){try{bool ok=true;if(x is MethodReference mr)ok=mr.DeclaringType is ArrayType||mr.Resolve()!=null;else if(x is FieldReference fr)ok=fr.Resolve()!=null;if(!ok)bad.Add("MEMBER "+x.FullName);}catch(Exception e){bad.Add("EXC "+x.FullName+" "+e.GetType().Name);}}
  foreach(var b in bad.OrderBy(x=>x).Take(60))Console.WriteLine("  BAD "+b);
  // harmony targets
  foreach(var t in types){
   var s=new List<string>();
   foreach(var o in new ICustomAttributeProvider[]{t}.Concat(t.Methods))foreach(var c in o.CustomAttributes.Where(c=>c.AttributeType.Name=="HarmonyPatch")){s.Add(string.Join(",",c.ConstructorArguments.Select(V)));}
   if(s.Count>0)Console.WriteLine("  HP "+t.FullName+" -> "+string.Join(" ; ",s)+"  ["+string.Join(",",t.Methods.Select(q=>q.Name).Where(n=>n=="Prefix"||n=="Postfix"||n=="Transpiler"||n=="Finalizer"))+"]");}
 }catch(Exception e){Console.WriteLine("ERR "+e.Message);}}}
 static string V(CustomAttributeArgument x)=>x.Value is CustomAttributeArgument[] z?"["+string.Join("|",z.Select(V))+"]":x.Value is TypeReference t?t.FullName:""+x.Value;}
