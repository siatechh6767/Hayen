// MCHOSE Ace 68 family, against a simulated keyboard built from the published byte layout.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class AceHallTests{
 public static readonly Device[] Devices={new SimAceKeys().Device,new SimAceKeys(0x2120).Device,new SimAceKeys(0x3024).Device,new SimAceKeys(0x300D).Device};
 static bool Only(byte[] a,byte[] b,params int[] at){return a.Length==b.Length&&Enumerable.Range(0,a.Length).All(i=>a[i]==b[i]||at.Contains(i));}
 static Dictionary<int,byte[]> Copy(SimAceKeys f){return f.Mem.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());}
 static bool Same(SimAceKeys f,Dictionary<int,byte[]> m){return m.All(x=>x.Value.SequenceEqual(f.Mem[x.Key]));}
 static string Hex(byte[] b,int at,int n){return BitConverter.ToString(b,at,n);}
 public static void Run(Action<string,bool> Ok){
  const string N="MCHOSE Ace: ";const int T=1024,W=T+83*8,Map=2048;var f=new SimAceKeys();var c=HallTests.Make(f);
  Ok(N+"found, 68 keys, no confirmation on the checked firmware",c.Kb!=null&&c.Def.Name=="MCHOSE Ace 68 Air III"&&c.Def.Keys.Count==68&&c.Def.Safe&&c.Trusted&&!c.Board.Remap&&c.Board.Url=="https://mchose.com/"&&c.Def.Keys.First(k=>k.Label=="Caps").Col==46);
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
  g=new SimAceKeys();g.Mem[4][2]=9;c=HallTests.Make(g);Ok(N+"unexpected profile table gets nothing",c.Kb==null&&g.Writes==0);g=new SimAceKeys();g.Mem[3]=new byte[]{0xFF,0xFF};c=HallTests.Make(g);Ok(N+"wrong identity gets nothing",c.Kb==null&&g.Writes==0);
 }}
