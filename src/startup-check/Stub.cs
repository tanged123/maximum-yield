using System;using System.IO;using System.Linq;using Mono.Cecil;using Mono.Cecil.Cil;
// usage: stub in-dir out-dir : gives native Unity methods empty bodies
class S{static void Def(MethodDefinition x,ILProcessor il){if(x.ReturnType.FullName!="System.Void"){if(x.ReturnType is ByReferenceType||x.ReturnType is PointerType){il.Emit(OpCodes.Ldc_I4_0);il.Emit(OpCodes.Conv_U);}
    else if(x.ReturnType is ArrayType at&&at.Rank==1){il.Emit(OpCodes.Ldc_I4_0);il.Emit(OpCodes.Newarr,at.ElementType);} // a search that finds nothing gives an empty list, never null
    else if(x.ReturnType.FullName=="System.IntPtr"){il.Emit(OpCodes.Ldc_I4,4096);il.Emit(OpCodes.Conv_I);}
    else{var v=new VariableDefinition(x.ReturnType);x.Body.Variables.Add(v);il.Emit(OpCodes.Ldloca,v);il.Emit(OpCodes.Initobj,x.ReturnType);il.Emit(OpCodes.Ldloc,v);}}il.Emit(OpCodes.Ret);}
// optional: GameObject.Fake answers TryGetComponent<T> and GetComponentsInChildren<T>(bool), for src/modpack-balance/check
static bool FakeComponents(ModuleDefinition m){if(Environment.GetEnvironmentVariable("FAKE_COMPONENTS")!="1")return false;
 var g=m.GetType("UnityEngine.GameObject");var ft=m.ImportReference(typeof(Func<object,Type,object>));var fd=new FieldDefinition("Fake",FieldAttributes.Public|FieldAttributes.Static,ft);g.Fields.Add(fd);
 var inv=m.ImportReference(typeof(Func<object,Type,object>).GetMethod("Invoke"));var gt=m.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle"));
 foreach(var x in g.Methods.Where(q=>q.HasGenericParameters&&q.GenericParameters.Count==1&&(q.Name=="TryGetComponent"&&q.Parameters.Count==1||q.Name=="GetComponentsInChildren"&&q.Parameters.Count==1&&q.ReturnType.IsArray))){
  x.Body=new MethodBody(x);var il=x.Body.GetILProcessor();var T=x.GenericParameters[0];bool tr=x.Name=="TryGetComponent";TypeReference want=tr?(TypeReference)T:new ArrayType(T);
  if(tr)il.Emit(OpCodes.Ldarg_1);
  il.Emit(OpCodes.Ldsfld,fd);il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldtoken,want);il.Emit(OpCodes.Call,gt);il.Emit(OpCodes.Callvirt,inv);il.Emit(OpCodes.Unbox_Any,want);
  if(tr){il.Emit(OpCodes.Stobj,T);il.Emit(OpCodes.Ldarg_1);il.Emit(OpCodes.Ldobj,T);il.Emit(OpCodes.Box,T);il.Emit(OpCodes.Ldnull);il.Emit(OpCodes.Cgt_Un);}
  il.Emit(OpCodes.Ret);}
 return true;}
static void Main(string[] a){var r=new DefaultAssemblyResolver();r.AddSearchDirectory(a[0]);
foreach(var f in Directory.GetFiles(a[0],"*.dll")){var n=Path.GetFileName(f);var o=Path.Combine(a[1],n);
 if(n=="mscorlib.dll"||n=="netstandard.dll"||n.StartsWith("System")||n.StartsWith("Mono.")||n.StartsWith("Microsoft."))continue;
 try{using(var m=ModuleDefinition.ReadModule(f,new ReaderParameters{AssemblyResolver=r})){bool ch=false;
  foreach(var t in m.GetTypes())foreach(var x in t.Methods){if(!(x.IsInternalCall||x.IsPInvokeImpl)||t.BaseType!=null&&t.BaseType.Name=="MulticastDelegate")continue;
   ch=true;x.ImplAttributes=MethodImplAttributes.IL|MethodImplAttributes.NoInlining;x.IsPInvokeImpl=false;x.Body=new MethodBody(x);var il=x.Body.GetILProcessor();x.Body.InitLocals=true;
   foreach(var p in x.Parameters)if(p.IsOut&&p.ParameterType is ByReferenceType b){il.Emit(OpCodes.Ldarg,p);il.Emit(OpCodes.Initobj,b.ElementType);}
   Def(x,il);}
  foreach(var t in m.GetTypes())foreach(var x in t.Methods){if(!x.HasBody)continue;
   string sp=null;if(t.Name=="ThrowHelper"&&t.Namespace=="UnityEngine.Bindings"&&x.ReturnType.FullName=="System.Void"){x.Body=new MethodBody(x);x.Body.GetILProcessor().Emit(OpCodes.Ret);ch=true;continue;}
   if(n=="UnityEngine.CoreModule.dll"&&t.Name=="Object"&&(x.Name=="op_Equality"||x.Name=="op_Inequality"||x.Name=="op_Implicit"||x.Name=="IsNativeObjectAlive")||n=="UnityEngine.CoreModule.dll"&&x.Name=="IsObjectMonoBehaviour"){x.Body=new MethodBody(x);var j=x.Body.GetILProcessor();j.Emit(OpCodes.Ldarg_0);
     if(x.Name=="op_Equality"||x.Name=="op_Inequality"){j.Emit(OpCodes.Ldarg_1);j.Emit(OpCodes.Ceq);if(x.Name=="op_Inequality"){j.Emit(OpCodes.Ldc_I4_0);j.Emit(OpCodes.Ceq);}}else{j.Emit(OpCodes.Ldnull);j.Emit(OpCodes.Cgt_Un);}j.Emit(OpCodes.Ret);ch=true;continue;}
   if(n=="UnityEngine.CoreModule.dll"&&(t.Name=="Component"||t.Name=="GameObject")&&(x.Name=="get_gameObject"||x.Name=="get_transform"||x.Name=="AddComponent"))sp=x.Name;
   if(sp==null&&!x.Body.Instructions.Any(i=>i.Operand is MethodReference q&&q.Name=="GetPinnableReference"))continue;
   ch=true;x.Body=new MethodBody(x);x.Body.InitLocals=true;var il=x.Body.GetILProcessor();
   if(sp!=null){var gu=m.ImportReference((sp=="AddComponent"?typeof(Activator).GetMethod("CreateInstance",new[]{typeof(Type)}):typeof(System.Runtime.Serialization.FormatterServices).GetMethod("GetUninitializedObject")));var gt=m.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle"));
     if(x.HasParameters&&x.Parameters.Count==1&&x.Parameters[0].ParameterType.FullName=="System.Type")il.Emit(OpCodes.Ldarg_1);else{il.Emit(OpCodes.Ldtoken,x.ReturnType);il.Emit(OpCodes.Call,gt);}
     il.Emit(OpCodes.Call,gu);if(x.ReturnType is GenericParameter)il.Emit(OpCodes.Unbox_Any,x.ReturnType);else il.Emit(OpCodes.Castclass,x.ReturnType);il.Emit(OpCodes.Ret);continue;}
   Def(x,il);}
  if(n=="UnityEngine.CoreModule.dll"&&FakeComponents(m))ch=true;
  if(ch)m.Write(o);else File.Copy(f,o,true);}}catch(Exception e){Console.WriteLine(n+" "+e.Message);File.Copy(f,o,true);}}}}
