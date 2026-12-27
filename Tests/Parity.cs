#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.FindFix;
using RomVaultCore.RvDB;
using System.Diagnostics;
using RVUtils;
string prev=Environment.CurrentDirectory;
var tmp=Directory.CreateTempSubdirectory();
try{
Environment.CurrentDirectory=tmp.FullName;
Settings.rvSettings=Settings.SetDefaults(out _);
Settings.rvSettings.DoNotReportFeedback=true;
RepairStatus.InitStatusCheck();
ReportError.Dialog=(m,c)=>throw new Exception(m);
ReportError.ErrorForm=m=>throw new Exception(m);
DB.Read(new ThreadWorker(null));
var root=DB.DirRoot.Child(0);
var ts=DB.DirRoot.Child(1);
var nodes=new List<RvFile>();
RvFile Add(RvFile p, int i, GotStatus got=GotStatus.Got,ulong? size=100,DatStatus dat=DatStatus.InDatCollect){
 var f=new RvFile(p.FileType==FileType.Zip?FileType.FileZip:FileType.File){Name="f"+nodes.Count,Size=size,CRC=BitConverter.GetBytes(i),SHA1=H(i,20),MD5=H(i,16)};
 f.SetDatGotStatus(dat,got);
 p.ChildAdd(f,p.ChildCount);
 nodes.Add(f);return f;
}
byte[] H(int i,int len){var a=new byte[len]; BitConverter.GetBytes(i).CopyTo(a,0);return a;}
RvFile Dir(RvFile p, string name, bool game=false){
 var d=new RvFile(game?FileType.Zip:FileType.Dir){Name=name,DatStatus=DatStatus.InDatCollect};
 if(game)d.Game=new RvGame(name);else d.Tree=new RvTreeRow();
 p.ChildAdd(d,p.ChildCount);return d;
}
var a=Dir(root,"A");var b=Dir(root,"B");
for(int i=1;i<=300;i++){
 var g=Add(a,i);var m=Add(b,i,GotStatus.NotGot);
 switch(i%10){
 case 0:m.CRC=null;break;
 case 1:m.CRC=null;m.SHA1=null;break;
 case 2:m.Size=300;break;
 case 3:m.SHA1=H(3+i,20);break;
 case 4:var other=Add(a,5000+i,GotStatus.Got,200);other.CRC=g.CRC;break;
 case 5:case 6:case 7:
  m.HeaderFileTypeSet=g.HeaderFileTypeSet=HeaderFileType.NES;
  g.AltCRC=g.CRC;g.AltSHA1=g.SHA1;g.AltMD5=g.MD5;g.AltSize=g.Size;
  g.CRC=H(i+1000,4);g.SHA1=H(i+1000,20);g.MD5=H(i+1000,16);g.Size=116;
  if(i%10>5)m.CRC=null;if(i%10==7)m.SHA1=null;break;
 case 8:Add(ts,i,GotStatus.Got,100,DatStatus.InToSort);break;
 case 9:Add(a,i);break;
 }
}
var z=Add(a,0,GotStatus.NotGot,0);z.CRC=z.SHA1=z.MD5=null;
var folder=Add(a,0,GotStatus.NotGot,null);folder.CRC=folder.SHA1=folder.MD5=null; folder.Name="folder/";
var un=Dir(root,"unselected");un.Tree.SetChecked(RvTreeRow.TreeSelect.UnSelected,true);
var u=Add(un,1);var sub=Dir(un,"selected");Add(sub,1);
var locked=Dir(root,"locked");locked.Tree.SetChecked(RvTreeRow.TreeSelect.Locked,true);Add(locked,22,GotStatus.NotGot);
var zip=Dir(root,"zip",true);
Add(zip,11000,GotStatus.Got,100,DatStatus.NotInDat);Add(zip,11000,GotStatus.NotGot);
Add(zip,11001,GotStatus.Corrupt);
Add(zip,11002,GotStatus.Got);Add(zip,11003,GotStatus.NotGot);
var singleton=Add(root,54321);
var z2=Dir(ts,"zerotest",true);z2.DatStatus=DatStatus.InToSort;
var zero=Add(z2,0,GotStatus.Got,0,DatStatus.InToSort);
zero.CRC=new byte[4];zero.SHA1=ByteUtils.ZeroByteSHA1;zero.MD5=ByteUtils.ZeroByteMD5;
Add(z2,80001,GotStatus.Got,120,DatStatus.InToSort);
for(int i=1;i<=140000;i++)Add(ts,100000+i,GotStatus.Got,100,DatStatus.InToSort);
DB.Write();var full=DB.DirRoot;
IEnumerable<RepStatus> Status(RvFile node){if(node.IsFile) yield return node.RepStatus;for(int i=0;i<node.ChildCount;i++)foreach(var status in Status(node.Child(i)))yield return status;}
foreach(bool complete in new[]{false,true}){
 Settings.rvSettings.DatRules[0].CompleteOnly=complete;
 DB.DirRoot=full;
 new ThreadWorker(FindFixes.ScanFiles).Start();
 var original=Status(full).ToArray();
 DB.DirRoot=null;
 using var browser=new CacheBrowser(Settings.rvSettings.CacheFile,default);
 var entries=browser.ReadPage(browser.Root,0,default);
 const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
 object New(Type type,params object[] args)=>Activator.CreateInstance(type,flags,null,args,null);
 Type Nested(string name)=>typeof(CacheBrowser).GetNestedType(name,System.Reflection.BindingFlags.NonPublic);
 object Call(object instance,string method,params object[] args)=>instance.GetType().GetMethod(method,flags).Invoke(instance,args);
 var token=CancellationToken.None;
 using var op=(IDisposable)New(typeof(CacheBrowser).Assembly.GetType("RomVaultCore.RvDB.CacheOperation"),token,null);
 using var reader=(IDisposable)New(Nested("BranchReader"),browser,entries,true,token);
 var pages=New(Nested("RepairPages"),reader,token);
 Call(op,"Load",reader);
 var report=(ReportStatus)Call(pages,"Find",Settings.rvSettings.CacheFile,null);
 var raw=(byte[])pages.GetType().GetField("_status",flags).GetValue(pages);
 var changes=raw.Select((v,i)=>(i,(RepStatus)v,original[i])).Where(t=>t.Item2!=0&&t.Item2!=t.Item3).ToArray();
 Console.WriteLine($"complete={complete} n={raw.Length} fixable={report.CountCanBeFixed()} differences={changes.Length}");
 foreach(var change in changes.Take(8))Console.WriteLine(change);
 if(changes.Length!=0||raw.Length!=original.Length)throw new Exception("mismatch");
}
}finally{Environment.CurrentDirectory=prev;tmp.Delete(true);}
