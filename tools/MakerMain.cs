// Runs the tests of one maker file alone: bash build/cc.sh Name && build/mk-Name.exe
using System;using System.IO;using Hayen;
static class MakerMain{static int Main(){int bad=0,all=0;var root=Path.Combine(Path.GetTempPath(),"Hayen-mk-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{MakerTests.Each((s,ok)=>{all++;if(!ok)bad++;Console.WriteLine((ok?"ok    ":"FAIL  ")+s);},root);}finally{Directory.Delete(root,true);}Console.WriteLine((all-bad)+"/"+all+" passed");return bad;}}
