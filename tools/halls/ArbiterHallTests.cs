// Arbiter Studio keyboards against a simulated one that follows the published frames.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class ArbiterHallTests{
 public static readonly Device[] Devices=new[]{0x2072,0x208E,0x2077,0xA005,0xA006,0xA003,0xA009,0xA001}.Select(p=>new SimArbiterKeys(p).Device).Concat(new[]{new SimArbiterKeys(0x2072,0xFF01).Device}).ToArray();
 static bool Reads(SimArbiterKeys s){return s.Log.All(x=>new[]{"02","41","35"}.Contains(x.Substring(3,2)));}
 public static void Run(Action<string,bool> Ok){
  var s=new SimArbiterKeys();var c=HallTests.Make(s);
  Ok("Polar 65: found, 68 keys",c.Kb!=null&&c.Def.Name=="Arbiter Polar 65"&&c.Def.Keys.Count==68&&c.Def.Keys.Select(k=>k.Col).Distinct().Count()==68);
  Ok("Polar 65: connecting only reads",s.Log.Count>0&&Reads(s)&&s.Bad==0);Ok("Polar 65: published request frames",s.Log[0]=="00-02-00-00"&&s.Log[1]=="00-41-00-01-30");
  Ok("Polar 65: values and limits",c.MagBase.Tunes.All(t=>t.Act==1000&&t.Down==1000&&t.Up==1000&&t.Rapid)&&c.Mag.MaxAct==3800&&c.Mag.MaxRt==2400&&c.Mag.MaxPairs==1&&c.MagBase.Pairs.Count==0&&c.Board.Url=="https://app.arbiterstudio.com/");
  Ok("Polar 65: places follow the published table",HallTests.Key(c,"W")==17&&HallTests.Key(c,"A")==31&&HallTests.Key(c,"D")==33&&HallTests.Key(c,"Space")==61&&HallTests.Key(c,"Fn")==63&&HallTests.Key(c,"Right")==67);
  Ok("Polar 65: asks the owner first",!c.Trusted);s.Log.Clear();c.MarkAll(new[]{17});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();Ok("Polar 65: nothing is written before that",s.Log.Count==0&&c.MagDirty);c.ResetSwitches();
  s.Travel[5*2]=0;s.Travel[5*2+1]=200;c.Scan().Wait();var was=(byte[])s.Travel.Clone();s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=500;t.Down=t.Up=200;return t;});
  Ok("Polar 65: W written, everything else as it was",s.Travel[34]==5&&s.Travel[35]==2&&s.Travel.Where((x,i)=>i!=34&&i!=35&&x!=was[i]).Count()==0&&!c.Bad&&!c.MagDirty);
  Ok("Polar 65: whole table in three packets",s.Log.Where(x=>x.StartsWith("00-40")).Select(x=>x.Substring(0,14)).SequenceEqual(new[]{"00-40-00-3B-30","00-40-00-3B-31","00-40-00-15-32"})&&s.Bad==0);
  s.Log.Clear();c.ApplySwitches().Wait();Ok("Polar 65: no change, nothing sent",s.Log.Count==0);c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);c.ApplySwitches().Wait();Ok("Polar 65: cancel sends nothing",s.Log.Count==0);c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);c.ResetSwitches();
  HallTests.Put(c,new[]{"W"},t=>{t.Down=700;return t;});Ok("Polar 65: one distance for both directions",s.Travel[35]==7&&HallTests.At(c,"W").Down==700&&HallTests.At(c,"W").Up==700);
  was=(byte[])s.Travel.Clone();s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok("Polar 65: rapid trigger cannot be switched off, nothing written",Reads(s)&&HallTests.At(c,"W").Rapid&&s.Travel.SequenceEqual(was));
  HallTests.Put(c,new[]{"W"},t=>{t.Down=200;t.Up=300;return t;});Ok("Polar 65: the press slider sets the one distance",!c.Bad&&s.Travel[35]==2&&HallTests.At(c,"W").Up==200);
  var s2=new SimArbiterKeys{FailAt=1};var c2=HallTests.Make(s2);HallTests.Put(c2,c2.Def.Keys.Select(k=>k.Label).ToArray(),t=>{t.Act=300;return t;});Ok("Polar 65: refused half way, old table back",c2.Bad&&s2.Travel.All(x=>x==10)&&HallTests.At(c2,"W").Act==1000);
  s2=new SimArbiterKeys{Forget=true};c2=HallTests.Make(s2);HallTests.Put(c2,new[]{"W"},t=>{t.Act=300;return t;});Ok("Polar 65: a change that does not stick is reported",c2.Bad&&HallTests.At(c2,"W").Act==1000);
  s.Log.Clear();HallTests.Pair(c,"A","D",0);Ok("Polar 65: SuperTap as the maker writes it",BitConverter.ToString(s.Super)=="00-01-01-00-1F-21"&&s.Log.Contains("00-34-00-06-00-01-01-00-1F-21")&&!s.Log.Any(x=>x.StartsWith("00-40"))&&c.MagBase.Pairs.Count==1&&!c.Bad);
  c.AddPair(HallTests.Key(c,"W"),HallTests.Key(c,"S"),0);Ok("Polar 65: only one pair",c.MagDraft.Pairs.Count==1);
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok("Polar 65: SuperTap off",s.Super[2]==0&&s.Super[4]==0x1F&&c.MagBase.Pairs.Count==0&&!c.Bad);
  s2=new SimArbiterKeys{FailSuper=0};c2=HallTests.Make(s2);HallTests.Pair(c2,"A","D",0);Ok("Polar 65: refused SuperTap puts the old record back",c2.Bad&&BitConverter.ToString(s2.Super)=="00-01-00-00-03-04"&&c2.MagBase.Pairs.Count==0);
  s2=new SimArbiterKeys();s2.Super=new byte[]{0,2,1,5,31,33};c2=HallTests.Make(s2);HallTests.Put(c2,new[]{"W"},t=>{t.Act=300;return t;});Ok("Polar 65: unknown SuperTap mode hidden and kept",c2.Mag.MaxPairs==0&&BitConverter.ToString(s2.Super)=="00-02-01-05-1F-21"&&!c2.Bad);
  s2=new SimArbiterKeys{Refuse=true};c2=HallTests.Make(s2);Ok("Polar 65: no SuperTap answer, the rest still works",c2.Kb!=null&&c2.Mag.MaxPairs==0);
  s2=new SimArbiterKeys(0x2072,0xFF01);c2=HallTests.Make(s2);Ok("Polar 65 older interface and Nimbus 65: no SuperTap, never asked",c2.Kb!=null&&c2.Mag.MaxPairs==0&&!s2.Log.Any(x=>x.StartsWith("00-35")));s2=new SimArbiterKeys(0x2077);c2=HallTests.Make(s2);Ok("Nimbus 65 found",c2.Def.Name=="Arbiter Nimbus 65"&&c2.Mag.MaxPairs==0);
  s2=new SimArbiterKeys(0xA003);c2=HallTests.Make(s2);Ok("Polar 65 PRO found",c2.Def.Name=="Arbiter Polar 65 PRO"&&c2.Def.Keys.Count==68&&!c2.Trusted);
  s2=new SimArbiterKeys(0xA009);c2=HallTests.Make(s2);HallTests.Pair(c2,"A","D",0);Ok("Polar 65+: longer SuperTap record, unknown bytes kept",BitConverter.ToString(s2.Super)=="00-07-08-01-01-00-1F-21-00-00"&&c2.MagBase.Pairs.Count==1&&!c2.Bad);
  s2=new SimArbiterKeys(0xA001);s2.Travel[162]=77;c2=HallTests.Make(s2);Ok("Polar 75 PRO: 81 keys",c2.Def.Name=="Arbiter Polar 75 PRO"&&c2.Def.Keys.Count==81&&HallTests.Key(c2,"D")==44&&HallTests.Key(c2,"Home")==80);
  HallTests.Put(c2,new[]{"Home"},t=>{t.Act=3800;return t;});Ok("Polar 75 PRO: last key written, empty place kept",s2.Travel[160]==38&&s2.Travel[162]==77&&!c2.Bad);
  s2=new SimArbiterKeys(0xA006);c2=HallTests.Make(s2);Ok("A006: recognised, nothing sent, page offered",c2.Kb==null&&c2.Items[0].Name=="Arbiter Polar 65"&&c2.Items[0].Url=="https://app.arbiterstudio.com/"&&s2.Log.Count==0);
  s2=new SimArbiterKeys();s2.Travel=new byte[140];c2=HallTests.Make(s2);c2.Trust().Wait();Ok("wrong table size: no control, only read",c2.Kb==null&&Reads(s2));
  Func<int,int,int,bool> own=(v,p,g)=>new Device{Vendor=v,Product=p,Page=g,Usage=1,Input=65,Output=65}.IsHall;Ok("other products of vendor 1A81 are not touched",!own(0x1A81,0x2073,0xFF01)&&!own(0x1A81,0x208E,0xFF01)&&!own(0x371C,0xA003,0xFF01)&&!own(0x371C,0x2072,0xFF02));
 }}
