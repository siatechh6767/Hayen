// AULA HERO line and MINI60 HE MAX, against simulated keyboards built from the published byte layouts.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class HeroHallTests{
 public static readonly Device[] Devices={new SimHeroKeys().Device,new SimHeroKeys(0x10B0).Device,new SimHeroKeys(0x106C).Device,new SimAulaMiniKeys().Device,new SimAulaMiniKeys(0xFEFC).Device};
 static bool Only(byte[] a,byte[] b,params int[] at){return a.Length==b.Length&&Enumerable.Range(0,a.Length).All(i=>a[i]==b[i]||at.Contains(i));}
 static string Hex(byte[] b){return BitConverter.ToString(b);}static string Dump(SimHeroKeys f){return string.Join("|",f.Keys.SelectMany(t=>t.OrderBy(x=>x.Key).Select(x=>x.Key+":"+Hex(x.Value))))+string.Join("|",f.Jobs.OrderBy(x=>x.Key).Select(x=>x.Key+":"+Hex(x.Value)));}
 static bool Throws(Action a){try{a();return false;}catch{return true;}}
 static System.Threading.Tasks.Task<bool> Say(bool b){return System.Threading.Tasks.Task.FromResult(b);}
 public static void Run(Action<string,bool> Ok){Hero(Ok,0x103E,"HERO cable: ");Hero(Ok,0x106C,"HERO receiver: ");HeroMap(Ok,0x103E,"HERO keys, cable: ");HeroMap(Ok,0x106C,"HERO keys, receiver: ");Models(Ok);Mini(Ok,0x80A1,"MINI60 cable: ");Mini(Ok,0xFEFC,"MINI60 receiver: ");MiniMap(Ok,0x80A1,"MINI60 keys, cable: ");MiniMap(Ok,0xFEFC,"MINI60 keys, receiver: ");}
 static void Hero(Action<string,bool> Ok,int product,string N){
  var f=new SimHeroKeys(product);var c=HallTests.Make(f);const int W=30,A=43,S=44,D=45;
  Ok(N+"found, 68 keys, asks first",c.Kb!=null&&c.Def.Name=="AULA HERO 68 XS"&&c.Def.Keys.Count==68&&!c.Def.Safe&&!c.Trusted&&!c.Board.View&&c.Board.Remap&&c.Layers==1&&HallTests.Key(c,"W")==W&&HallTests.Key(c,"Fn")==72&&c.Board.Url=="https://hero.aulastar.com/");
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0);Ok(N+"published identity frame",f.Log[0]=="09-82-01-00-01-00-06"+string.Concat(Enumerable.Repeat("-00",56))+"-6C");Ok(N+"published light frame checksums",f.Log.Any(x=>x.StartsWith("09-84-01-")&&x.EndsWith("-70"))&&f.Log.Any(x=>x.StartsWith("09-84-06-")&&x.EndsWith("-6B")));
  var q=HallTests.At(c,"Q");Ok(N+"values in the keyboard's unit",q.Act==1000&&!q.Rapid&&q.Down==100&&q.Top==0&&q.Bottom==0&&c.Mag.MaxAct==3400&&c.Mag.MinAct==100&&c.Mag.MaxDead==500&&c.Mag.MaxPairs==20&&c.Mag.Modes.Length==4);
  Ok(N+"rate and light",c.Board.Rate==2000&&c.Board.Rates.Length==4&&c.Board.Zones.Count==2&&c.Board.Lights[0].Effect==9&&c.Board.Lights[0].Bright==12&&c.Board.Lights[0].Speed==1&&c.Board.Lights[0].Many&&c.Board.Lights[1].Bright==2);
  c.MarkAll(new[]{W});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();c.SetRate(8000).Wait();Ok(N+"nothing written before the owner allows it",f.Writes==0);c.ResetSwitches();
  string all=Dump(f);f.Keys[0][W][2]=1;f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=500;t.Rapid=true;t.Down=50;t.Up=1500;return t;});
  Ok(N+"W: right bytes, mark kept",Hex(f.Keys[0][W])=="00-64-01"&&Hex(f.Keys[1][W])=="01-00-0A-01-2C-00"&&Hex(f.Keys[2][W])=="00-1A-00-19-00-00"&&!c.Bad&&!c.MagDirty&&f.Writes==2);
  f.Keys[0][W]=new byte[]{0,200,0};f.Keys[1][W]=new byte[6];Ok(N+"no other key changed",Dump(f)==all);c.Scan().Wait();
  HallTests.Put(c,new[]{"W"},t=>{t.Top=200;return t;});Ok(N+"dead zone switched on",Hex(f.Keys[2][W])=="00-28-00-00-00-01"&&!c.Bad);HallTests.Put(c,new[]{"W"},t=>{t.Top=0;return t;});Ok(N+"and off, distance stays stored",Hex(f.Keys[2][W])=="00-28-00-00-00-00"&&!c.Bad);
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);c.MarkAll(new[]{S});c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>Say(false);c.ApplySwitches().Wait();Ok(N+"cancel writes nothing",f.Writes==w&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,o)=>Say(true);
  HallTests.Put(c,c.Def.Keys.Where(k=>k.Label!="Shift"&&k.Label!="Ctrl"&&k.Label!="Alt").Select(k=>k.Label).ToArray(),t=>{t.Rapid=true;t.Down=t.Up=300;return t;});Ok(N+"many keys at once",f.Keys[1].Values.Count(v=>v[0]==1&&v[2]==60)==c.Marked.Count&&c.Marked.Count>60&&!c.Bad);
  // SOCD
  f.Jobs[42]=new byte[]{2,0,42,0,0,0,41,0,1,0,0,0,200};c.Scan().Wait();all=Dump(f);HallTests.Pair(c,"A","D",Array.IndexOf(c.Mag.Modes,Magnet.Last));
  Ok(N+"pair written as documented",f.Log.Any(x=>x.StartsWith("09-12-00-04-01-00-06-02-00-2B-00-2D-01"))&&f.Jobs.Count==3&&c.MagBase.Pairs.Count==1&&!c.Bad);
  HallTests.Pair(c,"A","D",Array.IndexOf(c.Mag.Modes,Magnet.Second));Ok(N+"other rule",f.Jobs[A][6]==4&&f.Jobs[D][6]==4&&c.MagBase.Pairs.Count==1&&!c.Bad);
  w=f.Writes;HallTests.Pair(c,"Caps","S",0);Ok(N+"key with another job refused",c.Bad&&f.Writes==w&&f.Jobs[42][0]==2);c.ResetSwitches();
  string two=Dump(f);f.Deaf=0x12;c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok(N+"pair not released: reported",c.Bad&&Dump(f)==two&&c.MagBase.Pairs.Count==1);f.Deaf=-1;c.ResetSwitches();
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok(N+"pair removed, everything as before",Dump(f)==all&&!c.Bad);
  // trouble on the way
  f.Deaf=0x19;HallTests.Put(c,new[]{"Q","E"},t=>{t.Act=700;t.Down=900;return t;});Ok(N+"half taken: both tables put back",c.Bad&&Dump(f)==all&&HallTests.At(c,"Q").Act==1000);f.Deaf=-1;c.ResetSwitches();
  f.Deaf=0x12;c.MarkAll(new[]{29});c.EditTune(t=>{t.Act=700;return t;});HallTests.Pair(c,"A","D",0);Ok(N+"pair not taken: switches put back too",c.Bad&&Dump(f)==all);f.Deaf=-1;c.ResetSwitches();
  f.Mute=f.Writes;HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"no answer is reported",c.Bad&&HallTests.At(c,"Q").Act==1000);f.Mute=-1;c.ResetSwitches();
  // rate and light
  c.SetRate(8000).Wait();Ok(N+"rate",f.Rate==4&&c.Board.Rate==8000&&f.Log.Any(x=>x.StartsWith("09-04-17-00-01-00-01-04-00")));f.Deaf=4;c.SetRate(1000).Wait();Ok(N+"rate not taken is reported",c.Bad&&f.Rate==4&&c.Board.Rate==8000);
  HallTests.Light(c,l=>{l.Bright=20;return l;});Ok(N+"light not taken is reported",c.Bad&&f.Main[5]==12);f.Deaf=-1;HallTests.Light(c,l=>{l.Bright=20;return l;});Ok(N+"brightness changes one byte",Hex(f.Main)=="09-07-FF-00-00-14-01"&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Effect=19;return l;});Ok(N+"custom effect, speed adjusted by the keyboard",Hex(f.Main)=="13-07-FF-00-00-14-00"&&!c.Bad&&!c.LightDirty);HallTests.Light(c,l=>{l.Many=false;l.Hue=170;l.Sat=255;return l;});Ok(N+"colour",f.Main[1]==0&&f.Main[2]==0&&f.Main[4]>250&&!c.Bad);
  c.PickZone(1);HallTests.Light(c,l=>{l.Effect=3;return l;});Ok(N+"side light",Hex(f.Side)=="03-07-00-00-00-02-01"&&!c.Bad);
  if(product==0x106C){f.Drop=3;HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"lost pieces are sent again",!c.Bad&&HallTests.At(c,"Q").Act==700);}
  var ok=new[]{"82","83","84","92","93","95","96","99","03","04","12","13","16","19"};Ok(N+"nothing outside the known commands was ever sent",f.Bad.Count==0&&f.Log.All(x=>ok.Contains(x.Substring(3,2))));
  f.Id=0x110000000003;c.ResetSwitches();w=f.Writes;Ok(N+"another keyboard in between gets nothing",Throws(()=>c.Mag.Write(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device,c.MagBase,c.MagBase))&&f.Writes==w);
 }
 static void Pick(Core c,string label){c.Pick(c.Def.Keys.First(k=>k.Label==label));c.ReadKey().Wait();}
 static void Key(Core c,string label,int code){Pick(c,label);c.SetTarget(code);c.WriteKey().Wait();}
 static string Drawn(Core c){return string.Join("|",c.Def.Keys.Select(k=>k.Label+":"+k.X+","+k.Y+","+k.Col));}
 static string Maps(SimHeroKeys f){return string.Join("|",f.Map.SelectMany(t=>t.OrderBy(x=>x.Key).Select(x=>x.Key+":"+Hex(x.Value))));}
 static void HeroMap(Action<string,bool> Ok,int product,string N){
  var f=new SimHeroKeys(product);var c=HallTests.Make(f);const int W=30,A=43,D=45;string all=Maps(f),rest=Dump(f),drawn=Drawn(c);
  Pick(c,"Esc");Ok(N+"published question for Esc",c.Current==41&&f.Log.Last(x=>x.StartsWith("09-83"))=="09-83-00-00-01-00-02-00-01"+string.Concat(Enumerable.Repeat("-00",54))+"-6F");
  Pick(c,"W");c.SetTarget(4);c.WriteKey().Wait();Ok(N+"nothing written before the owner allows it",f.Writes==0&&c.Current==26);c.Trust().Wait();
  c.WriteKey().Wait();Ok(N+"W types A: right bytes",f.Log.Any(x=>x.StartsWith("09-03-00-00-01-00-06-00-1E-00-00-00-04-00"))&&Hex(f.Map[0][W])=="00-00-00-04"&&!c.Bad&&c.Current==4&&f.Writes==1);
  c.Scan().Wait();Ok(N+"same drawing after a scan",Drawn(c)==drawn&&c.LabelOf(c.Def.Keys.First(k=>k.Label=="W"))=="A");
  HallTests.Put(c,new[]{"W"},t=>{t.Act=500;return t;});HallTests.Pair(c,"W","D",0);Ok(N+"switches and SOCD still go by the key itself",Hex(f.Keys[0][W])=="00-64-00"&&Hex(f.Keys[0][A])=="00-C8-00"&&f.Jobs.Count==2&&f.Jobs.ContainsKey(W)&&f.Jobs.ContainsKey(D)&&!c.Bad);
  int w=f.Writes;Key(c,"W",5);Ok(N+"a SOCD key is refused",c.Bad&&f.Writes==w&&Hex(f.Map[0][W])=="00-00-00-04");c.DropPair(c.MagDraft.Pairs[0]);HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});Key(c,"W",26);Key(c,"W",6);c.UndoKey().Wait();Ok(N+"undo: everything as before",Maps(f)==all&&Dump(f)==rest&&!c.Bad);
  Key(c,"W",228);Ok(N+"modifier as a bit",Hex(f.Map[0][W])=="00-10-00-00"&&c.Current==228&&!c.Bad);Key(c,"W",26);Pick(c,"Win");Ok(N+"modifier read from its bit",c.Current==227);Key(c,"Win",57);Ok(N+"modifier key replaced",Hex(f.Map[0][68])=="00-00-00-39"&&!c.Bad);c.UndoKey().Wait();Ok(N+"and back",Maps(f)==all);
  w=f.Writes;Key(c,"Fn",4);Ok(N+"Fn is refused",f.Writes==w&&c.Current==Codes.Fn);foreach(var x in new[]{new byte[]{3,1,1,0},new byte[]{2,0,0,0xE9},new byte[]{1,1,1,0},new byte[]{0,1,6,0},new byte[]{0,1,0,41},new byte[]{0,3,0,0},new byte[]{0xFF,0xFF,0xFF,0xFF},new byte[]{0,0,0,0xAF}}){f.Map[0][W]=x;Key(c,"W",4);Ok(N+"job "+Hex(x)+" is refused",f.Writes==w&&c.Current==Codes.Other);}f.Map[0][W]=new byte[]{0,0,0,26};
  Key(c,"W",200);Ok(N+"a number without a key is refused",f.Writes==w&&c.Bad);f.Jobs[W]=new byte[]{1,0,W,0,0,0,26,0,1};Key(c,"W",4);Ok(N+"toggle key is refused",c.Bad&&f.Writes==w);f.Jobs.Clear();
  f.Deaf=3;Key(c,"W",4);Ok(N+"ignored write is reported",c.Bad&&Maps(f)==all);f.Deaf=-1;f.Garble=1;Key(c,"W",4);Ok(N+"wrongly stored: old key put back",c.Bad&&Maps(f)==all&&f.Garble==0);f.Mute=f.Writes;Key(c,"W",4);Ok(N+"no answer is reported",c.Bad&&Maps(f)==all);f.Mute=-1;
  c.SaveKeyboard().Wait();Key(c,"W",4);Key(c,"Win",57);c.RestoreKeyboard().Wait();Ok(N+"profile restored",Maps(f)==all&&!c.Bad);if(product==0x106C){f.Drop=3;Key(c,"W",4);Ok(N+"lost pieces are sent again",!c.Bad&&Hex(f.Map[0][W])=="00-00-00-04");Key(c,"W",26);}
  Ok(N+"only known commands, normal layer only",f.Bad.Count==0&&f.Log.All(x=>!x.StartsWith("09-83-01")&&!x.StartsWith("09-03-01"))&&Dump(f)==rest);
  Pick(c,"W");w=f.Writes;f.Id=0x110000000003;c.SetTarget(4);c.WriteKey().Wait();Ok(N+"another keyboard in between gets nothing",f.Writes==w);
  f=new SimHeroKeys(product);f.Map[0].Remove(50);c=HallTests.Make(f);Ok(N+"unreadable keymap leaves the rest",c.Kb!=null&&!c.Board.Remap&&c.Mag!=null&&c.Board.Zones.Count==2&&c.Def.Keys.Count==68);
  f=new SimHeroKeys(product);foreach(int k in f.Map[0].Keys.ToArray())f.Map[0][k]=new byte[]{0,0,0,4};c=HallTests.Make(f);Ok(N+"drawing does not depend on what keys type",Drawn(c)==drawn);
 }
 static void MiniMap(Action<string,bool> Ok,int product,string N){
  var f=new SimAulaMiniKeys(product);var c=HallTests.Make(f);const int W=34*4;string drawn=Drawn(c);Func<Dictionary<int,byte[]>> copy=()=>f.Mem.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());var m=copy();Func<bool> same=()=>m.All(x=>x.Value.SequenceEqual(f.Mem[x.Key]));Func<int,string> at=o=>BitConverter.ToString(f.Mem[0x12],o,4);
  Key(c,"W",5);Ok(N+"W types B: documented entry",at(W)=="02-00-05-00"&&!c.Bad&&c.Current==5);Ok(N+"nothing else changed",Only(f.Mem[0x12],m[0x12],Enumerable.Range(W,4).ToArray())&&m.All(x=>x.Key==0x12||x.Value.SequenceEqual(f.Mem[x.Key])));
  c.Scan().Wait();Ok(N+"same drawing after a scan",Drawn(c)==drawn&&c.LabelOf(c.Def.Keys.First(k=>k.Label=="W"))=="B");HallTests.Put(c,new[]{"W"},t=>{t.Act=3000;return t;});Ok(N+"switches still go by the key itself",f.Mem[0x17][34*8+2]==0x2C&&!c.Bad);HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});
  int w=f.Writes;HallTests.Pair(c,"W","S",0);Ok(N+"no SOCD on a changed key",c.Bad&&f.Writes==w);c.ResetSwitches();HallTests.Pair(c,"A","D",0);w=f.Writes;Key(c,"A",5);Ok(N+"SOCD key is refused",f.Writes==w&&c.Current==Codes.Other);c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();c.UndoKey().Wait();Ok(N+"undo: every byte as before",same()&&!c.Bad);
  Key(c,"W",225);Ok(N+"modifier as a bit",at(W)=="02-02-00-00"&&c.Current==225&&!c.Bad);c.UndoKey().Wait();Pick(c,"Win");Ok(N+"factory modifier",c.Current==227);Key(c,"Win",4);c.UndoKey().Wait();Ok(N+"changed and back",same());
  w=f.Writes;foreach(var l in new[]{"Esc","Caps","Fn"}){Key(c,l,4);Ok(N+l+" is refused",f.Writes==w&&!Codes.Basic(c.Current));}foreach(var x in new[]{new byte[]{3,0xE9,0,0},new byte[]{1,4,0,0},new byte[]{2,1,6,0},new byte[]{2,0,4,1},new byte[]{2,3,0,0},new byte[]{2,0,0,0}}){x.CopyTo(f.Mem[0x12],W);Key(c,"W",4);Ok(N+"job "+Hex(x)+" is refused",f.Writes==w&&!Codes.Basic(c.Current));}new byte[4].CopyTo(f.Mem[0x12],W);
  Key(c,"W",200);Ok(N+"a number without a key is refused",f.Writes==w&&c.Bad);f.Deaf=0x22;Key(c,"W",4);Ok(N+"ignored write is reported",c.Bad&&same());f.Deaf=-1;f.Garble=1;Key(c,"W",4);Ok(N+"another byte stored wrongly: old table put back",c.Bad&&same()&&f.Garble==0);
  c.SaveKeyboard().Wait();Key(c,"W",4);Key(c,"Q",7);c.RestoreKeyboard().Wait();Ok(N+"profile restored",same()&&!c.Bad);Ok(N+"only known commands",f.Bad.Count==0&&f.Log.All(x=>!x.StartsWith("AA-16")&&!x.StartsWith("AA-26")));
  Pick(c,"W");w=f.Writes;f.Mem[0x10][6]=1;c.SetTarget(4);c.WriteKey().Wait();Ok(N+"wrong identity gets nothing",f.Writes==w);
  f=new SimAulaMiniKeys(product);f.Mem[0x10][8]=0x54;c=HallTests.Make(f);Key(c,"W",4);Ok(N+"other firmware asks first",f.Writes==0&&c.Board.Remap&&!c.Trusted);
 }
 static void Models(Action<string,bool> Ok){
  const string N="HERO models: ";foreach(var x in new[]{new{Id=0x110000000003L,Name="AULA HERO 68 HE",Keys=68},new{Id=0x110000000005L,Name="AULA HERO 84 HE",Keys=84},new{Id=0x110000000016L,Name="AULA HERO 87 HE",Keys=87},new{Id=0x11000000003FL,Name="AULA HERO 99 HE",Keys=102},new{Id=0x140000000001L,Name="AULA HERO 100",Keys=104}}){
   var g=new SimHeroKeys{Id=x.Id,Unit=10};var c=HallTests.Make(g);Ok(N+x.Name,c.Kb!=null&&c.Def.Name==x.Name&&c.Def.Keys.Count==x.Keys&&!c.Trusted&&HallTests.At(c,"Q").Act==2000&&g.Writes==0&&g.Bad.Count==0&&c.Def.Keys.Select(k=>k.X+","+k.Y).Distinct().Count()==x.Keys);}
  var j=new SimHeroKeys{Id=0x11000000003F};j.Keys[0][96]=new byte[3];var e=HallTests.Make(j);Ok(N+"a key that is not there is not drawn",e.Def.Keys.Count==101);
  foreach(var g in new[]{new SimHeroKeys{Id=0x110000000028},new SimHeroKeys{Id=0x990000000001},new SimHeroKeys(0x106C){Id=0x110000000003}}){var c=HallTests.Make(g);Ok(N+"unproven model is sent to the maker's page",c.Kb==null&&!c.Items[0].Ready&&c.Items[0].Url=="https://hero.aulastar.com/"&&g.Log.Count==1&&g.Writes==0);}
  j=new SimHeroKeys{Unit=7};Ok(N+"odd unit gets nothing",HallTests.Make(j).Kb==null&&j.Writes==0);j=new SimHeroKeys{Unit=10};foreach(var k in j.Keys[0].Values){k[0]=3;k[1]=232;}Ok(N+"values that cannot be in that unit get nothing",HallTests.Make(j).Kb==null&&j.Writes==0);
  j=new SimHeroKeys{Caps=0x77};e=HallTests.Make(j);Ok(N+"no SOCD without the keyboard saying so",e.Mag.MaxPairs==0&&e.Mag.Modes.Length==0&&!j.Log.Any(x=>x.StartsWith("09-92")));
 }
 static void Mini(Action<string,bool> Ok,int product,string N){
  var f=new SimAulaMiniKeys(product);var c=HallTests.Make(f);const int W=34*8;int piece=product==0x80A1?56:24;
  Ok(N+"found, 61 keys, no confirmation on the checked firmware",c.Kb!=null&&c.Def.Name=="AULA MINI60 HE MAX"&&c.Def.Keys.Count==61&&c.Def.Safe&&c.Trusted&&c.Board.Remap&&c.Layers==1&&HallTests.Key(c,"W")==34);
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0);Ok(N+"documented first frame",f.Log[0].StartsWith("AA-10-"+piece.ToString("X2")+"-00-00-00-"+(piece==56?"01":"00")+"-00-00"));
  Ok(N+"values",c.MagBase.Tunes.All(t=>t.Act==1000&&t.Rapid&&t.Down==100&&t.Up==100)&&c.Mag.MaxAct==3800&&c.Mag.MinRt==20&&c.Mag.MaxRt==2000&&!c.Mag.HasTop&&c.Board.Rate==8000&&c.Board.Lights[0].Effect==3&&c.Board.Lights[0].Bright==4&&c.Board.Lights[0].Many);
  var m=f.Mem.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());HallTests.Put(c,new[]{"W"},t=>{t.Act=3000;t.Down=50;t.Up=80;return t;});Ok(N+"W: right bytes, type and flags kept",BitConverter.ToString(f.Mem[0x17],W,8)=="05-81-2C-01-05-00-08-00"&&!c.Bad&&!c.MagDirty);Ok(N+"nothing else changed",Only(f.Mem[0x17],m[0x17],Enumerable.Range(W,8).ToArray())&&Only(f.Mem[0x12],m[0x12]));
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok(N+"rapid trigger off",BitConverter.ToString(f.Mem[0x17],W,8)=="05-80-2C-01-00-00-00-00"&&!c.Bad&&!HallTests.At(c,"W").Rapid);HallTests.Put(c,new[]{"W"},t=>{t.Rapid=true;return t;});Ok(N+"and on, with the distances it had",BitConverter.ToString(f.Mem[0x17],W,8)=="05-80-2C-01-05-00-08-00"&&!c.Bad);
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>Say(false);c.ApplySwitches().Wait();Ok(N+"cancel writes nothing",f.Writes==w);c.ResetSwitches();c.Ask=(h,t,o)=>Say(true);
  m=f.Mem.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());HallTests.Pair(c,"A","D",0);Ok(N+"pair as captured",BitConverter.ToString(f.Mem[0x12],49*4,4)=="0B-03-04-07"&&BitConverter.ToString(f.Mem[0x12],51*4,4)=="0B-03-04-07"&&Only(f.Mem[0x12],m[0x12],Enumerable.Range(196,4).Concat(Enumerable.Range(204,4)).ToArray())&&!c.Bad&&c.MagBase.Pairs.Count==1);
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok(N+"pair removed",f.Mem[0x12].SequenceEqual(m[0x12])&&!c.Bad);w=f.Writes;HallTests.Pair(c,"Caps","S",0);Ok(N+"key with another job refused",c.Bad&&f.Writes==w);c.ResetSwitches();HallTests.Pair(c,"A","Fn",0);Ok(N+"Fn refused",c.Bad&&f.Writes==w);c.ResetSwitches();
  f.Deaf=0x22;c.MarkAll(new[]{HallTests.Key(c,"Q")});c.EditTune(t=>{t.Act=700;return t;});HallTests.Pair(c,"A","D",0);Ok(N+"pair not taken: switches put back too",c.Bad&&f.Mem[0x17].SequenceEqual(m[0x17])&&f.Mem[0x12].SequenceEqual(m[0x12]));f.Deaf=0x27;c.ResetSwitches();HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"switches not taken: reported",c.Bad&&HallTests.At(c,"Q").Act==1000);f.Deaf=-1;c.ResetSwitches();
  c.SetRate(4000).Wait();Ok(N+"rate: one byte",f.Mem[0x11][5]==5&&Only(f.Mem[0x11],m[0x11],5)&&c.Board.Rate==4000);f.Deaf=0x21;c.SetRate(1000).Wait();Ok(N+"rate not taken is reported",c.Bad&&f.Mem[0x11][5]==5);f.Deaf=-1;
  HallTests.Light(c,l=>{l.Bright=5;l.Effect=1;return l;});Ok(N+"light: two bytes",f.Mem[0x13][0]==1&&f.Mem[0x13][9]==5&&Only(f.Mem[0x13],m[0x13],0,9)&&!c.Bad&&!c.LightDirty);Ok(N+"nothing outside the known commands was ever sent",f.Bad.Count==0);
  var g=new SimAulaMiniKeys(product);g.Mem[0x10][8]=0x54;c=HallTests.Make(g);Ok(N+"other firmware asks first",c.Kb!=null&&!c.Trusted&&g.Writes==0);g=new SimAulaMiniKeys(product){Name="USB Keyboard"};c=HallTests.Make(g);Ok(N+"other product name asks first",c.Kb!=null&&!c.Trusted);
  g=new SimAulaMiniKeys(product);g.Mem[0x10][6]=1;c=HallTests.Make(g);Ok(N+"wrong identity gets nothing",c.Kb==null&&g.Writes==0);g=new SimAulaMiniKeys(product);g.Mem[0x17][92*8]=0;c=HallTests.Make(g);Ok(N+"another board on the same number gets nothing",c.Kb==null&&g.Writes==0);
 }}
