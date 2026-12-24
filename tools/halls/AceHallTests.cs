// MCHOSE Ace 68 family, against a simulated keyboard built from the published byte layout.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class AceHallTests{
 public static readonly Device[] Devices={new SimAceKeys().Device,new SimAceKeys(0x2120).Device,new SimAceKeys(0x3024).Device,new SimAceKeys(0x300D).Device};
 static bool Only(byte[] a,byte[] b,params int[] at){return a.Length==b.Length&&Enumerable.Range(0,a.Length).All(i=>a[i]==b[i]||at.Contains(i));}
 static Dictionary<int,byte[]> Copy(SimAceKeys f){return f.Mem.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());}
 static bool Same(SimAceKeys f,Dictionary<int,byte[]> m){return m.All(x=>x.Value.SequenceEqual(f.Mem[x.Key]));}
 static string Hex(byte[] b,int at,int n){return BitConverter.ToString(b,at,n);}
 /// Reads a key and gives it another job, the way the page does.
 static void Remap(Core c,string label,int code){if(!c.Trusted)c.Trust().Wait();c.Pick(c.Def.Keys.First(k=>k.Label==label));c.ReadKey().Wait();c.SetTarget(code);c.WriteKey().Wait();}
 static string Drawing(Core c){return string.Join("|",c.Def.Keys.OrderBy(k=>k.Col).Select(k=>k.Col+":"+k.Label+":"+k.X+":"+k.Y+":"+k.W));}
 static void Keymap(Action<string,bool> Ok){
  const string N="MCHOSE Ace keys: ";const int Map=2048,Fn=Map+512,W=Map+83*3;var f=new SimAceKeys();var c=HallTests.Make(f);string drawn=Drawing(c);
  Ok(N+"published keymap start",Hex(f.Mem[8],Map,48)=="10-00-08-10-00-37-10-00-20-10-00-0D-10-00-14-10-00-2D-10-02-00-10-00-0C-10-00-2A-10-00-19-10-00-4B-10-01-00-10-00-0F-10-00-4F-F0-FF-01-00-00-00");
  var m=Copy(f);f.Log.Clear();Remap(c,"W",4);var sent=f.Log.Where(x=>x.StartsWith("55-09")).ToArray();
  Ok(N+"W types A: one full piece at the right place",sent.Length==1&&f.Writes==1&&sent[0].Substring(12,11)=="38-E0-08-00"&&Hex(f.Mem[8],W,3)=="10-00-04"&&!c.Bad&&c.Current==4);
  Ok(N+"every other byte, layer, profile and table untouched",Only(f.Mem[8],m[8],W,W+1,W+2)&&f.Mem.Keys.Where(k=>k!=8).All(k=>f.Mem[k].SequenceEqual(m[k])));
  c.Scan().Wait();Ok(N+"drawing stays where it was",Drawing(c)==drawn&&c.Def.Keys.Count==68&&c.LabelOf(c.Def.Keys.First(k=>k.Col==83))=="A");
  HallTests.Put(c,new[]{"W"},t=>{t.Act=700;return t;});Ok(N+"switch settings still reach the W place",f.Mem[0xA0][1024+83*8+2]==69&&Only(f.Mem[0xA0],m[0xA0],1024+83*8+2)&&!c.Bad);m[0xA0]=(byte[])f.Mem[0xA0].Clone();
  HallTests.Pair(c,"W","S",0);Ok(N+"SOCD of a remapped key uses its place and its new job",Hex(f.Mem[8],W,3)=="94-00-50"&&Hex(f.Mem[8],Map+80*3,3)=="94-01-53"&&Hex(f.Mem[0xA4],256,12)=="10-00-04-10-00-16-10-00-16-10-00-04"&&!c.Bad);
  int w=f.Writes;Remap(c,"W",5);Ok(N+"SOCD key refused, nothing written",f.Writes==w&&c.Current==Codes.Other);c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok(N+"SOCD removed, remapped job is back",Hex(f.Mem[8],W,3)=="10-00-04"&&!c.Bad);
  Remap(c,"W",26);Ok(N+"back by hand",Same(f,m)&&!c.Bad);Remap(c,"W",22);c.UndoKey().Wait();Ok(N+"undo",Same(f,m)&&!c.Bad&&!c.CanUndo);
  // modifiers
  Remap(c,"Caps",224);Ok(N+"modifier stored as a mask",Hex(f.Mem[8],Map+46*3,3)=="10-01-00"&&c.Current==224&&!c.Bad);c.UndoKey().Wait();Remap(c,"A",231);Ok(N+"right Win",Hex(f.Mem[8],Map+81*3,3)=="10-80-00"&&!c.Bad);c.UndoKey().Wait();
  c.Pick(c.Def.Keys.First(k=>k.Col==6));c.ReadKey().Wait();Ok(N+"left Shift read",c.Current==225);c.SetTarget(57);c.WriteKey().Wait();Ok(N+"and changed",Hex(f.Mem[8],Map+18,3)=="10-00-39"&&!c.Bad);c.UndoKey().Wait();Ok(N+"all undone",Same(f,m));
  // Fn layer
  c.SetLayer(1);Remap(c,"Q",58);Ok(N+"Fn layer: its own place, base layer kept",Hex(f.Mem[8],Fn+12,3)=="10-00-3A"&&Only(f.Mem[8],m[8],Fn+12,Fn+13,Fn+14)&&!c.Bad);c.UndoKey().Wait();Ok(N+"Fn layer undo",Same(f,m));c.SetLayer(0);
  // jobs that are not plain keys
  w=f.Writes;Remap(c,"Fn",4);Ok(N+"Fn key refused",c.Current==Codes.Fn&&f.Writes==w);
  foreach(var e in new[]{new byte[]{0x92,0,20},new byte[]{0x90,1,0},new byte[]{0x91,1,0},new byte[]{0x70,2,0},new byte[]{0x30,0xE2,0},new byte[]{0x20,1,0},new byte[]{0x93,0,9},new byte[]{0x95,0,9},new byte[]{0x10,1,6},new byte[]{0x10,3,0},new byte[]{0x10,0,1},new byte[]{0xF0,0x35,0},new byte[]{0x55,0,4}}){e.CopyTo(f.Mem[8],Map+12);w=f.Writes;Remap(c,"Q",4);Ok(N+"left alone: "+BitConverter.ToString(e),c.Current==Codes.Other&&f.Writes==w&&Hex(f.Mem[8],Map+12,3)==BitConverter.ToString(e));}
  new byte[]{0x10,0,0}.CopyTo(f.Mem[8],Map+12);Remap(c,"Q",4);Ok(N+"disabled key read as nothing",c.Current==0&&f.Writes==w);m[8].CopyTo(f.Mem[8],0);
  new byte[]{0x94,0,4}.CopyTo(f.Mem[8],Map+46*3);w=f.Writes;Remap(c,"Q",4);Ok(N+"partner of a pair refused",c.Bad&&f.Writes==w);m[8].CopyTo(f.Mem[8],0);
  // save and restore
  c.SaveKeyboard().Wait();Remap(c,"W",4);Remap(c,"Caps",224);c.SetLayer(1);Remap(c,"Q",58);c.SetLayer(0);w=f.Writes;c.RestoreKeyboard().Wait();Ok(N+"backup restores both layers",Same(f,m)&&f.Writes==w+3&&!c.Bad);
  // trouble
  f.Deaf=9;Remap(c,"W",4);Ok(N+"ignored write is reported",c.Bad&&Same(f,m));f.Deaf=-1;
  f.Garble=9;f.Garbles=2;Remap(c,"W",4);Ok(N+"garbled twice: old layer back",c.Bad&&Same(f,m)&&f.Garble==-1);f.Garble=9;f.Garbles=1;Remap(c,"W",4);Ok(N+"garbled once: written again",!c.Bad&&Only(f.Mem[8],m[8],W+2)&&f.Mem[8][W+2]==4);c.UndoKey().Wait();
  f.Mute=f.Writes;Remap(c,"W",4);Ok(N+"no answer is reported",c.Bad&&Same(f,m));f.Mute=-1;
  // the keyboard itself switches profile or mode
  c.Pick(c.Def.Keys.First(k=>k.Label=="W"));c.ReadKey().Wait();c.SetTarget(4);w=f.Writes;f.Mem[4][0]=0;c.WriteKey().Wait();Ok(N+"other profile meanwhile: nothing written",c.Bad&&f.Writes==w);c.Scan().Wait();Remap(c,"W",4);Ok(N+"after a new scan that profile is changed",Hex(f.Mem[8],83*3,3)=="10-00-04"&&Hex(f.Mem[8],W,3)=="10-00-1A"&&!c.Bad);c.UndoKey().Wait();f.Mem[4][0]=1;c.Scan().Wait();
  c.Pick(c.Def.Keys.First(k=>k.Label=="W"));c.ReadKey().Wait();f.Mem[5][65]=6;c.WriteKey().Wait();Ok(N+"Mac mode meanwhile: nothing written",c.Bad&&Same(f,new Dictionary<int,byte[]>{{8,m[8]}}));c.Scan().Wait();Ok(N+"not offered in Mac mode, the rest works",c.Kb!=null&&!c.Board.Remap&&c.Board.Keys==null&&c.Layers==1&&c.Board.Mag!=null);f.Mem[5][65]=4;c.Scan().Wait();Ok(N+"and offered again afterwards",c.Board.Remap&&c.Layers==2&&Drawing(c)==drawn);
  Ok(N+"only valid frames",f.Bad.Count==0);f=new SimAceKeys();f.Mem[8]=f.Mem[8].Take(Map+400).ToArray();c=HallTests.Make(f);Ok(N+"Fn layer cannot be read: no keys, switches still work",c.Kb!=null&&!c.Board.Remap&&c.Layers==1);f.Bad.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=700;return t;});Ok(N+"and can be changed",!c.Bad&&f.Writes==1);f=new SimAceKeys();HallTests.Make(f);
  Ok(N+"connecting sends reading commands only",f.Log.All(x=>"03 04 05 07 08 A0 A4".Split(' ').Contains(x.Substring(3,2))));
 }
 public static void Run(Action<string,bool> Ok){
  Keymap(Ok);
  const string N="MCHOSE Ace: ";const int T=1024,W=T+83*8,Map=2048;var f=new SimAceKeys();var c=HallTests.Make(f);
  Ok(N+"found, 68 keys, no confirmation on the checked firmware",c.Kb!=null&&c.Def.Name=="MCHOSE Ace 68 Air III"&&c.Def.Keys.Count==68&&c.Def.Safe&&c.Trusted&&c.Board.Remap&&c.Layers==2&&c.Board.Url=="https://mchose.com/"&&c.Def.Keys.First(k=>k.Label=="Caps").Col==46);
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0&&f.Log.Count>20);
  Ok(N+"published read frame of profile 2",f.Log.Contains("55-A0-00-3C-38-00-04-00"+string.Concat(Enumerable.Repeat("-00",56))));
  var q=HallTests.At(c,"Q");Ok(N+"published key record",q.Act==310&&q.Rapid&&q.Down==100&&q.Up==130&&q.Top==150&&q.Bottom==150);
  Ok(N+"limits",c.Mag.MinAct==100&&c.Mag.MaxAct==3400&&c.Mag.MinRt==20&&c.Mag.MaxRt==3400&&c.Mag.MaxDead==500&&c.Mag.Step==10&&c.Mag.Modes.Length==4);
  Ok(N+"rate and light",c.Board.Rate==8000&&c.Board.Rates.Length==4&&c.Board.Zones.Count==2&&c.Board.Lights[0].Effect==2&&c.Board.Lights[0].Bright==100&&c.Board.Lights[0].Speed==2&&c.Board.Lights[0].Many&&c.Board.Lights[1].Effect==1&&c.Board.Lights[1].Bright==80);
  // one key
  var m=Copy(f);f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=3000;t.Down=50;t.Up=3000;t.Top=0;t.Bottom=200;return t;});
  Ok(N+"W: right bytes",Hex(f.Mem[0xA0],W,8)=="A0-01-2B-01-04-00-2B-29"&&!c.Bad&&!c.MagDirty);Ok(N+"nothing else changed, other profiles neither",Only(f.Mem[0xA0],m[0xA0],Enumerable.Range(W,8).ToArray())&&Only(f.Mem[8],m[8])&&Only(f.Mem[5],m[5]));
  var sent=f.Log.Where(x=>x.StartsWith("55-A1")).ToArray();Ok(N+"one full piece sent",sent.Length==1&&sent[0].Substring(12,2)=="38"&&f.Writes==1);
  c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==1);c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);c.ApplySwitches().Wait();Ok(N+"cancel writes nothing",f.Writes==1&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok(N+"rapid trigger off",f.Mem[0xA0][W+1]==0&&!c.Bad);HallTests.Put(c,new[]{"W"},t=>{t.Rapid=true;return t;});Ok(N+"and on",f.Mem[0xA0][W+1]==1&&!c.Bad);
  // finer steps, factory mode 2, spare bits
  new byte[]{0xA1,2,0x95,0xE9,0x31,1,0x31,0}.CopyTo(f.Mem[0xA0],W);c.Scan().Wait();q=HallTests.At(c,"W");Ok(N+"finer steps read",q.Act==4060&&q.Down==(0x131+1)*5&&q.Up==50*10&&q.Rapid);
  HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;t.Down=500;return t;});Ok(N+"finer steps, mode, switch type and spare bits kept",Hex(f.Mem[0xA0],W,8)=="A1-02-63-E8-63-00-31-00"&&!c.Bad);
  HallTests.Put(c,new[]{"W"},t=>{t.Down=3000;return t;});Ok(N+"distance too long for the finer steps",Hex(f.Mem[0xA0],W,8)=="A1-02-63-E0-2B-01-31-00"&&HallTests.At(c,"W").Down==3000&&!c.Bad);
  // last piece moves back
  f.Log.Clear();HallTests.Put(c,new[]{"W","Q"},t=>{t.Act=1200;return t;});Ok(N+"two keys, two pieces",f.Log.Count(x=>x.StartsWith("55-A1"))==2&&!c.Bad);
  // SOCD
  m=Copy(f);HallTests.Pair(c,"A","D",Array.IndexOf(c.Mag.Modes,Magnet.First));int A=81,D=82;
  Ok(N+"pair: both keys, two slots, mirrored rule",Hex(f.Mem[8],Map+A*3,6)=="94-00-52-94-01-51"&&Hex(f.Mem[0xA4],256,12)=="10-00-04-10-00-07-10-00-07-10-00-04"&&f.Mem[0xA0][T+A*8+1]==0x11&&f.Mem[0xA0][T+D*8+1]==0x21&&c.MagBase.Pairs.Count==1&&!c.Bad);
  Ok(N+"pair: nothing else changed",Only(f.Mem[8],m[8],Enumerable.Range(Map+A*3,6).ToArray())&&Only(f.Mem[0xA4],m[0xA4],Enumerable.Range(256,12).ToArray())&&Only(f.Mem[0xA0],m[0xA0],T+A*8+1,T+D*8+1));
  HallTests.Pair(c,"D","A",0);Ok(N+"pair turned round, last input wins",Hex(f.Mem[8],Map+A*3,6)=="94-01-52-94-00-51"&&f.Mem[0xA0][T+A*8+1]==1&&c.MagBase.Pairs.Count==1&&c.MagBase.Pairs[0].A==D&&!c.Bad);
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok(N+"pair removed, everything as before",Same(f,m)&&!c.Bad&&c.MagBase.Pairs.Count==0);
  new byte[]{0x92,0,20}.CopyTo(f.Mem[8],Map+46*3);new byte[]{0x10,0,41,0x10,1,0}.CopyTo(f.Mem[0xA4],256);new byte[]{0x92,1,20}.CopyTo(f.Mem[8],Map+512+46*3);HallTests.Pair(c,"A","D",1);Ok(N+"slots of other features left alone, on every layer",Hex(f.Mem[8],Map+A*3,6)=="94-02-52-94-03-51"&&Hex(f.Mem[0xA4],256,6)=="10-00-29-10-01-00"&&f.Mem[0xA0][T+A*8+1]==0x31&&!c.Bad);
  int w=f.Writes;HallTests.Pair(c,"Caps","S",0);Ok(N+"key with another job refused",c.Bad&&f.Writes==w);c.ResetSwitches();c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();
  new byte[]{0x94,5,82}.CopyTo(f.Mem[8],Map+1024+81*3);w=f.Writes;HallTests.Pair(c,"A","D",0);Ok(N+"key paired on another layer refused",c.Bad&&f.Writes==w);m[8].CopyTo(f.Mem[8],0);m[0xA4].CopyTo(f.Mem[0xA4],0);
  f.Mem[5][64+1]=6;c.Scan().Wait();HallTests.Pair(c,"A","D",0);Ok(N+"Mac mode uses the Mac layer",f.Mem[8][Map+1024+A*3]==0x94&&f.Mem[8][Map+A*3]==0x10&&!c.Bad);c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();f.Mem[5][64+1]=4;c.Scan().Wait();
  // trouble on the way
  m=Copy(f);f.Deaf=9;c.EditTune(t=>t);c.MarkAll(new[]{HallTests.Key(c,"Q")});c.EditTune(t=>{t.Act=700;return t;});HallTests.Pair(c,"A","D",0);Ok(N+"keymap not taken: all three tables put back",c.Bad&&Same(f,m)&&c.MagBase.Pairs.Count==0);f.Deaf=-1;c.ResetSwitches();
  f.Deaf=0xA1;HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"switches not taken: reported",c.Bad&&Same(f,m)&&HallTests.At(c,"Q").Act==1200);f.Deaf=-1;c.ResetSwitches();
  f.Garble=0xA1;HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"garbled once: written again",!c.Bad&&HallTests.At(c,"Q").Act==700&&Only(f.Mem[0xA0],m[0xA0],T+4*8+2));
  w=f.Writes;f.Mute=w;HallTests.Put(c,new[]{"Q"},t=>{t.Act=800;return t;});Ok(N+"no answer: reported after three tries",c.Bad&&HallTests.At(c,"Q").Act==700&&f.Log.Count(x=>x.StartsWith("55-A1"))>=3);f.Mute=-1;c.ResetSwitches();
  // rate and light
  m=Copy(f);c.SetRate(1000).Wait();Ok(N+"rate: one half byte",f.Mem[5][64+4]==4&&Only(f.Mem[5],m[5],68)&&c.Board.Rate==1000);f.Mem[5][68]=0x24;c.SetRate(4000).Wait();Ok(N+"rate: scan rate kept",f.Mem[5][68]==0x22&&!c.Bad);
  f.Deaf=6;c.SetRate(8000).Wait();Ok(N+"rate not taken is reported",c.Bad&&c.Board.Rate==4000&&f.Mem[5][68]==0x22);f.Deaf=-1;
  m=Copy(f);HallTests.Light(c,l=>{l.Bright=40;l.Speed=4;l.Effect=4;return l;});Ok(N+"light: three bytes, speed reversed",f.Mem[5][72]==4&&f.Mem[5][73]==40&&f.Mem[5][74]==0&&Only(f.Mem[5],m[5],72,73,74)&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Hue=170;l.Sat=255;l.Many=false;return l;});Ok(N+"light: blue",f.Mem[5][76]==0&&f.Mem[5][78]<5&&f.Mem[5][80]>250&&f.Mem[5][77]==0&&!c.Bad);
  m=Copy(f);c.PickZone(1);HallTests.Light(c,l=>{l.Effect=4;return l;});Ok(N+"light box: one byte",f.Mem[5][64+24]==4&&Only(f.Mem[5],m[5],88)&&!c.Bad);
  Ok(N+"nothing outside the known commands was ever sent",f.Bad.Count==0&&f.Log.All(x=>"03 04 05 06 07 08 09 A0 A1 A4 A5".Split(' ').Contains(x.Substring(3,2))));
  // other firmware and models
  var g=new SimAceKeys();g.Mem[3][0]=0x17;c=HallTests.Make(g);Ok(N+"other firmware asks first",c.Kb!=null&&!c.Def.Safe&&!c.Trusted);c.MarkAll(new[]{HallTests.Key(c,"Q")});c.EditTune(t=>{t.Act=700;return t;});c.ApplySwitches().Wait();c.SetRate(1000).Wait();Ok(N+"and writes nothing before",g.Writes==0);HallTests.Put(c,new[]{"Q"},t=>{t.Act=700;return t;});Ok(N+"but does after",g.Writes==1&&!c.Bad);
  foreach(var x in new[]{0x2120,0x3024,0x300D}){g=new SimAceKeys(x);c=HallTests.Make(g);Ok(N+c.Def.Name+" drawn, asks first",c.Def.Keys.Count==(x==0x300D?87:68)&&!c.Def.Safe&&c.Board.Zones.Count==(x==0x2120?2:1)&&g.Writes==0&&g.Bad.Count==0);}
  g=new SimAceKeys();Array.Clear(g.Mem[7],0,40);c=HallTests.Make(g);Ok(N+"unexpected keymap gets nothing",c.Kb==null&&!c.Items[0].Ready&&c.Items[0].Url!=null&&g.Writes==0);
  foreach(var x in new[]{0x2120,0x3024,0x300D}){g=new SimAceKeys(x);c=HallTests.Make(g);c.Pick(c.Def.Keys.First(k=>k.Label=="Q"));c.ReadKey().Wait();c.SetTarget(4);c.WriteKey().Wait();bool held=g.Writes==0;Remap(c,"Q",4);Ok(N+c.Def.Name+": keys only after the owner allows it",held&&c.Layers==2&&g.Writes==1&&Hex(g.Mem[8],Map+4*3,3)=="10-00-04"&&!c.Bad&&g.Bad.Count==0);}
  g=new SimAceKeys();g.Mem[4][2]=9;c=HallTests.Make(g);Ok(N+"unexpected profile table gets nothing",c.Kb==null&&g.Writes==0);g=new SimAceKeys();g.Mem[3]=new byte[]{0xFF,0xFF};c=HallTests.Make(g);Ok(N+"wrong identity gets nothing",c.Kb==null&&g.Writes==0);
 }}
