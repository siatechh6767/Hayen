// Arbiter Studio keyboards against a simulated one that follows the published frames.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class ArbiterHallTests{
 public static readonly Device[] Devices=new[]{0x2072,0x208E,0x2077,0xA005,0xA006,0xA003,0xA009,0xA001}.Select(p=>new SimArbiterKeys(p).Device).Concat(new[]{new SimArbiterKeys(0x2072,0xFF01).Device}).ToArray();
 static bool Reads(SimArbiterKeys s){return s.Log.All(x=>new[]{"02","41","5B","35"}.Contains(x.Substring(3,2)));}
 /// Reads a key and gives it another job, the way the page does.
 static void Remap(Core c,int slot,int code){if(!c.Trusted)c.Trust().Wait();c.Pick(c.Def.Keys.First(k=>k.Col==slot));c.ReadKey().Wait();c.SetTarget(code);c.WriteKey().Wait();}
 static string Drawing(Core c){return string.Join("|",c.Def.Keys.OrderBy(k=>k.Col).Select(k=>k.Col+":"+k.Label+":"+k.X+":"+k.Y+":"+k.W));}
 static bool Only(byte[] a,byte[] b,params int[] at){return a.Length==b.Length&&Enumerable.Range(0,a.Length).All(i=>a[i]==b[i]||at.Contains(i));}
 static int Sent(SimArbiterKeys s){return s.Log.Count(x=>x.StartsWith("00-5A")||x.StartsWith("00-40")||x.StartsWith("00-34"));}
 static void Keymap(Action<string,bool> Ok){
  const string N="Arbiter keys: ";var s=new SimArbiterKeys();var c=HallTests.Make(s);var was=(byte[])s.Map.Clone();string drawn=Drawing(c);
  Ok(N+"Polar 65 has one layer, asked for in three packets",c.Board.Remap&&c.Layers==1&&s.Log.Where(x=>x.StartsWith("00-5B")).SequenceEqual(new[]{"00-5B-00-01-30","00-5B-00-01-31","00-5B-00-01-32"}));
  c.Pick(c.Def.Keys.First(k=>k.Col==17));c.ReadKey().Wait();c.SetTarget(4);c.WriteKey().Wait();Ok(N+"nothing before the owner allows it",Sent(s)==0&&c.Current==26);
  c.Trust().Wait();s.Log.Clear();Remap(c,17,4);var w=s.Log.Where(x=>x.StartsWith("00-5A")).ToArray();
  Ok(N+"W types A: whole table in three packets",w.Select(x=>x.Substring(0,14)).SequenceEqual(new[]{"00-5A-00-3B-30","00-5A-00-3B-31","00-5A-00-15-32"})&&w[0].StartsWith("00-5A-00-3B-30-1B-00-31-00")&&s.Bad==0);
  Ok(N+"one byte differs, switches and SuperTap untouched",s.Map[34]==65&&Only(s.Map,was,34)&&s.Travel.All(x=>x==10)&&Sent(s)==3&&c.Current==4&&!c.Bad);
  c.Scan().Wait();Ok(N+"drawing stays where it was",Drawing(c)==drawn&&c.LabelOf(c.Def.Keys.First(k=>k.Col==17))=="A");HallTests.Put(c,new[]{"W"},t=>{t.Act=500;return t;});Ok(N+"switch settings still reach the W place",s.Travel[34]==5&&s.Travel[62]==10&&!c.Bad);
  c.UndoKey().Wait();Ok(N+"undo",s.Map.SequenceEqual(was)&&!c.Bad);
  Remap(c,30,224);Ok(N+"Caps Lock to left Ctrl",s.Map[60]==162&&!c.Bad);Remap(c,30,229);Ok(N+"and to right Shift",s.Map[60]==161&&!c.Bad);Remap(c,30,57);Ok(N+"back by hand",s.Map.SequenceEqual(was));Remap(c,44,69);Ok(N+"left Shift to F12",s.Map[88]==123&&!c.Bad);c.UndoKey().Wait();
  // every key of the main layer reads as what its cap says, and can be given to another key
  bool all=true;foreach(var k in c.Def.Keys.Where(k=>k.Label!="Fn"&&k.Col!=16).ToArray()){c.Pick(k);c.ReadKey().Wait();all&=Codes.Short(c.Current)==k.Label;int code=c.Current;Remap(c,16,code);all&=!c.Bad&&s.Map[32]==was[k.Col*2];}Remap(c,16,20);Ok(N+"all codes both ways",all&&s.Map.SequenceEqual(was));
  int n=Sent(s);Remap(c,63,4);Ok(N+"Fn key refused",c.Current==Codes.Fn&&Sent(s)==n);foreach(var e in new[]{new byte[]{249,0},new byte[]{250,0},new byte[]{173,0},new byte[]{42,0},new byte[]{87,1},new byte[]{1,0}}){e.CopyTo(s.Map,34);Remap(c,17,4);Ok(N+"left alone: "+BitConverter.ToString(e),c.Current==Codes.Other&&Sent(s)==n&&s.Map[34]==e[0]&&s.Map[35]==e[1]);}was.CopyTo(s.Map,0);
  s.Map[21]=7;Remap(c,17,4);Ok(N+"unknown second byte of another key kept",s.Map[21]==7&&s.Map[34]==65&&!c.Bad);was.CopyTo(s.Map,0);
  n=Sent(s);foreach(int code in new[]{70,83,89,101,231}){Remap(c,17,code);Ok(N+"no known code for "+Codes.Name(code)+", nothing written",c.Bad&&Sent(s)==n);}
  // SuperTap names its keys by place
  HallTests.Pair(c,"A","D",0);n=Sent(s);Remap(c,31,5);Ok(N+"SuperTap key refused",c.Bad&&Sent(s)==n);Remap(c,33,5);Ok(N+"its partner as well",c.Bad&&Sent(s)==n);Remap(c,32,5);Ok(N+"others are fine, pair kept",!c.Bad&&s.Map[64]==66&&BitConverter.ToString(s.Super)=="00-01-01-00-1F-21");c.UndoKey().Wait();
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Remap(c,31,5);Ok(N+"free again once SuperTap is off",!c.Bad&&s.Map[62]==66);HallTests.Pair(c,"A","D",0);Ok(N+"SuperTap still finds the A place",s.Super[4]==31&&s.Super[5]==33&&!c.Bad);
  s=new SimArbiterKeys();s.Super=new byte[]{0,2,1,5,31,33};c=HallTests.Make(s);Remap(c,31,5);Ok(N+"also in a SuperTap mode that is not known",c.Bad&&Sent(s)==0);
  s=new SimArbiterKeys{Refuse=true};c=HallTests.Make(s);Ok(N+"not offered when SuperTap cannot be read",c.Kb!=null&&!c.Board.Remap&&Sent(s)==0);
  s=new SimArbiterKeys{NoMap=true};c=HallTests.Make(s);HallTests.Put(c,new[]{"W"},t=>{t.Act=300;return t;});Ok(N+"keymap cannot be read: switches still work",!c.Board.Remap&&c.Layers==1&&s.Travel[34]==3&&!c.Bad);
  s=new SimArbiterKeys();s.Map=s.Map.Take(134).ToArray();c=HallTests.Make(s);Ok(N+"unexpected size: not offered",c.Kb!=null&&!c.Board.Remap&&Sent(s)==0);
  // trouble
  for(int at=0;at<3;at++){s=new SimArbiterKeys{FailMap=at};c=HallTests.Make(s);Remap(c,at==0?17:at==1?40:67,4);Ok(N+"packet "+(at+1)+" refused: old table back",c.Bad&&s.Map.SequenceEqual(was));}
  s=new SimArbiterKeys{Forget=true};c=HallTests.Make(s);Remap(c,17,4);Ok(N+"ignored write is reported",c.Bad&&s.Map.SequenceEqual(was));
  foreach(int p in new[]{0x2077,0x208E,0xA005}){s=new SimArbiterKeys(p);c=HallTests.Make(s);Remap(c,17,4);Ok(N+c.Def.Name+string.Format(" {0:X4}: one layer",p),c.Layers==1&&s.Map[34]==65&&!c.Bad&&s.Bad==0);}
  // models with an Fn layer
  foreach(int p in new[]{0xA003,0xA009,0xA001}){
   s=new SimArbiterKeys(p);c=HallTests.Make(s);was=(byte[])s.Map.Clone();drawn=Drawing(c);int keys=p==0xA001?81:68,packs=p==0xA001?6:5,q=HallTests.Key(c,"Q");string name=N+c.Def.Name+": ";c.SaveKeyboard().Wait();
   Ok(name+"two layers, "+packs+" packets",c.Board.Remap&&c.Layers==2&&s.Map.Length==keys*4&&s.Log.Contains("00-5B-00-01-"+packs+(packs-1))&&Sent(s)==0&&s.Bad==0);
   Remap(c,q,4);Ok(name+"main layer",Only(s.Map,was,q*2)&&s.Map[q*2]==65&&!c.Bad&&s.Log.Count(x=>x.StartsWith("00-5A"))==packs);
   c.SetLayer(1);Remap(c,q,58);Ok(name+"Fn layer",Only(s.Map,was,q*2,(keys+q)*2)&&s.Map[(keys+q)*2]==112&&!c.Bad);c.UndoKey().Wait();Ok(name+"Fn layer undo",Only(s.Map,was,q*2));
   int last=keys-1;if(p==0xA001){Remap(c,last,74);Ok(name+"last key of the last layer",s.Map[(keys+last)*2]==36&&!c.Bad);}else{int z=Sent(s);Remap(c,last,74);Ok(name+"reserved code on the Fn layer refused",c.Current==Codes.Other&&Sent(s)==z);}
   int shift=HallTests.Key(c,"Shift"),m=Sent(s);Remap(c,shift,4);Ok(name+"SuperTap switch on the Fn layer refused",c.Current==Codes.Other&&Sent(s)==m);
   c.SetLayer(0);c.Scan().Wait();Ok(name+"drawing stays",Drawing(c)==drawn);c.RestoreKeyboard().Wait();Ok(name+"backup restores both layers",s.Map.SequenceEqual(was)&&!c.Bad&&s.Travel.All(x=>x==10)&&s.Bad==0);
  }
  s=new SimArbiterKeys(0xA009);c=HallTests.Make(s);HallTests.Pair(c,"A","D",0);Remap(c,33,5);Ok(N+"Polar 65+: longer SuperTap record, key refused",c.Bad&&!s.Log.Any(x=>x.StartsWith("00-5A")));
 }
 public static void Run(Action<string,bool> Ok){
  Keymap(Ok);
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
