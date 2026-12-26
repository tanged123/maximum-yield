// Run under Mono against the real game DLLs: checks the choice logic and that the patch applies.
using System;using System.IO;using System.Reflection;using System.Runtime.Serialization;using System.Collections.Generic;
using BepInEx.Configuration;using BepInEx.Logging;using HarmonyLib;using UnityEngine;
class T{
 static T1 N<T1>(){return (T1)FormatterServices.GetUninitializedObject(typeof(T1));}
 static AircraftDefinition Add(string k){var d=N<AircraftDefinition>();d.jsonKey=k;d.unitName=k;d.aircraftParameters=N<AircraftParameters>();d.aircraftParameters.takeoffMusic=N<AudioClip>();Encyclopedia.Lookup[k]=d;return d;}
 static void Is(string n,bool ok){Console.WriteLine((ok?"ok   ":"FAIL ")+n);if(!ok)Environment.ExitCode=1;}
 static void Main(){
  var P=typeof(TakeoffMusic.Plugin);var f=BindingFlags.NonPublic|BindingFlags.Static;
  AccessTools.Property(typeof(BepInEx.Paths),"BepInExConfigPath").SetValue(null,Path.GetFullPath("bep.cfg"),null);
  if(File.Exists("t.cfg"))File.Delete("t.cfg");
  var cfg=new ConfigFile("t.cfg",true);
  P.GetMethod("Init",f).Invoke(null,new object[]{cfg,new ManualLogSource("t")});
  Encyclopedia.Lookup=new Dictionary<string,UnitDefinition>();
  foreach(var k in "CAS1 FastBomber1 CargoJet1 COIN EW1 Fighter1 SmallFighter1 Multirole1 UCAV1 AttackHelo1 Darkreach trainer UtilityHelo1 QuadVTOL1 VTOLTrainer1".Split(' '))Add(k);
  var b1=Add("B1B_Lancer");var jf=Add("JF17_Thunder");var su=Add("Su57_Felon");Add("F15EX_MTD");Add("RafaleM_AC8");
  P.GetMethod("AddSettings",f).Invoke(null,null);
  Func<AircraftDefinition,AudioClip,object[]> C=(d,c)=>{var a=new object[]{d,c};var r=P.GetMethod("Choose",f).Invoke(null,a);return new object[]{r,a[1]};};
  Func<string,AudioClip> M=k=>((AircraftDefinition)Encyclopedia.Lookup[k]).aircraftParameters.takeoffMusic;
  Is("B-1B gets AB-4 music",ReferenceEquals(C(b1,M("B1B_Lancer"))[1],M("FastBomber1")));
  Is("JF-17 gets Vortex music",ReferenceEquals(C(jf,M("JF17_Thunder"))[1],M("SmallFighter1")));
  Is("Su-57 keeps its own",ReferenceEquals(C(su,M("Su57_Felon"))[1],M("Su57_Felon")));
  var other=N<AudioClip>();Is("a clip from elsewhere is swapped too",ReferenceEquals(C(b1,other)[1],M("FastBomber1")));
  var a2=new object[]{other};P.GetMethod("BeforeCrossFade",f).Invoke(null,a2);Is("music outside takeoff untouched",ReferenceEquals(a2[0],other));
  ConfigEntry<string> e;cfg.TryGetEntry("Takeoff music","B1B_Lancer",out e);
  e.Value="None";Is("None plays nothing",!(bool)C(b1,M("B1B_Lancer"))[0]);
  e.Value="Original";Is("Original restores",ReferenceEquals(C(b1,M("B1B_Lancer"))[1],M("B1B_Lancer")));
  foreach(string c in ((AcceptableValueList<string>)e.Description.AcceptableValues).AcceptableValues){if(c=="None"||c=="Original")continue;e.Value=c;var r=C(b1,M("B1B_Lancer"))[1];Is("track "+c,!ReferenceEquals(r,M("B1B_Lancer"))&&r!=null);}
  // Aircraft.CheckRadarAlt can't be patched here: desktop Mono lacks an API that the Aircraft class needs. The J-20 mod patches it in game.
  var m=AccessTools.Method(typeof(MusicManager),"CrossFadeMusic");
  new Harmony("t").Patch(m,new HarmonyMethod(P,"BeforeCrossFade"));
  Is("music patch applies",Harmony.GetPatchInfo(m).Prefixes.Count==1);
  Console.WriteLine(File.ReadAllText("t.cfg").Substring(0,900));
 }}
