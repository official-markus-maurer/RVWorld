#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using System.Text;
string previous = Environment.CurrentDirectory;
var temp = Directory.CreateTempSubdirectory();
void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
RvFile Dir(RvFile parent, string name){
 var child = new RvFile(FileType.Dir){Name=name,DatStatus=DatStatus.InDatCollect,Tree=new RvTreeRow()};
 parent.ChildAdd(child);
 return child;
}
try{
 Environment.CurrentDirectory=temp.FullName;
 Settings.rvSettings=Settings.SetDefaults(out _);
 Settings.rvSettings.SetRegExRules();
 string path=Settings.rvSettings.CacheFile;
 RepairStatus.InitStatusCheck();
 DB.Read(new ThreadWorker(null));
 var rom=DB.DirRoot.Child(0);
 var ts=DB.DirRoot.Child(1);
 var optional=new RvFile(FileType.Dir){Tree=new RvTreeRow(),DatStatus=DatStatus.InToSort,Name="offline"};DB.DirRoot.ChildAdd(optional,2);
 Directory.CreateDirectory(ts.FullName);
 string source=Path.Combine(ts.FullName,"source.bin");
 File.WriteAllText(source,"123456789");
 var parent=Dir(rom,"Parent");
 var dat=new RvDat(new BinaryReader(new MemoryStream(new byte[10])));
 parent.DirDatAdd(dat);
 var target=Dir(parent,"Target");
 target.Dat=dat;
 target.Tree.SetChecked(RvTreeRow.TreeSelect.UnSelected,true);
 Directory.CreateDirectory(target.FullName);
 var file=new RvFile(FileType.File){Name="target.bin",Size=9,CRC=[0xcb,0xf4,0x39,0x26]};
 file.FileStatusSet(FileStatus.SizeFromDAT|FileStatus.CRCFromDAT);
 file.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
 file.Dat=dat;
 target.ChildAdd(file);
 string dest=file.FullName;
 var other=Dir(parent,"Unrelated");
 other.Tree.SetChecked(RvTreeRow.TreeSelect.Locked,true);
 for(int i=0;i<2000;i++){
   var f=new RvFile(FileType.File){Name="Other"+i.ToString("D6"),DatStatus=DatStatus.InDatCollect,Size=187, CRC=new byte[4], SHA1=new byte[20], MD5=new byte[16]};
   other.ChildAdd(f,i);
 }
 var trailer=Dir(rom,"Z");
 trailer.ChildAdd(new RvFile(FileType.File){Name="last", DatStatus=DatStatus.InDatCollect});
 DB.Write(); DB.DirRoot=null;
 var orig=File.ReadAllBytes(path);
 var b=new CacheBrowser(path,default);
 CacheEntry Get(params string[] parts){
   var node=b.Root;
   foreach(string part in parts)node=b.ReadPage(node,0,default).Single(r=>r.Name==part);
   return node;
 }
 CacheEntry Target()=>Get("RomVault","Parent","Target");
 var t=Target();var s=Get("ToSort");
 Check(b.RepairDestinations.Count==1&&b.RepairDestinations[0].Name=="ToSort","optional destination");
 using var cancel=new CancellationTokenSource();
 try{b.Scan([t,s],EScanLevel.Level2,cancel.Token,new CancelOnSave(cancel));throw new Exception("cancel failed");}
 catch(OperationCanceledException){}
 Check(!File.Exists(path+"Backup")&&orig.SequenceEqual(File.ReadAllBytes(path)),"cancelled cache modified");
 Check(Directory.GetFiles(".","*.tmp").Length==0&&DB.DirRoot==null,"cleanup");
 b=b.Scan([t,s,t],EScanLevel.Level2,default);
 Check(orig.SequenceEqual(File.ReadAllBytes(path+"Backup")),"save no backup");
 Check(Get("ToSort").Files==1&&Get("ToSort").Present==1,"ToSort didn't scan");
 Check(Target().Selection==RvTreeRow.TreeSelect.UnSelected,"checkbox");
 var scan=File.ReadAllBytes(path);
 using(var held=File.Open(path+".paged.lock",FileMode.CreateNew,FileAccess.Write,FileShare.None)){
  try{b.Scan([Target()],EScanLevel.Level2,default);throw new Exception("lock failed");}catch(IOException){}
 }
 File.Delete(path+".paged.lock");
 Check(scan.SequenceEqual(File.ReadAllBytes(path)),"concurrent change");
 Settings.rvSettings.CacheFile="different.cache";
 try{b.Scan([Target()],EScanLevel.Level2,default);throw new Exception("unconfigured");}catch(InvalidOperationException){}
 Settings.rvSettings.CacheFile=path;
 try{b.Scan([t],EScanLevel.Level2,default);throw new Exception("stale");}catch(ArgumentException){}
 bool preview=false;
 var same=b.FindAndFix([Target()],text=>{Console.WriteLine(text);preview=true;return false;},default);
 Check(preview&&b==same&&scan.SequenceEqual(File.ReadAllBytes(path))&&!File.Exists(dest)&&File.Exists(source),"decline");
 b=b.FindAndFix([Target()],text=>true,default);
 Check(File.ReadAllText(dest)=="123456789"&&Target().Present==1,"repair");
 Check(scan.SequenceEqual(File.ReadAllBytes(path+"Backup")),"second backup");
 Check(Get("RomVault","Parent","Unrelated").Files==2000&&Get("RomVault","Z").Files==1,"sibling");
 Check(Target().Selection==RvTreeRow.TreeSelect.UnSelected,"checkbox after repair");
 Check(Directory.GetFiles(".","*.tmp").Length==0&&Directory.GetFiles(".","*.lock").Length==0,"residue");
 long record=Target().Offset;
 b.Dispose();
 DB.Read(new ThreadWorker(null));
 var reload=DB.DirRoot.Child(0).Child(0);
 Check(ReferenceEquals(reload.DirDat(0),reload.Child(0).Child(0).Dat),"inherited dat table");
 Check(reload.Child(0).Child(0).GotStatus==GotStatus.Got&&reload.Child(1).ChildCount==2000&&reload.Child(1).Tree.Checked==RvTreeRow.TreeSelect.Locked,"reload");
 DB.DirRoot=null;
 var originalPath=path;
 path=Settings.rvSettings.CacheFile="extra-flags.cache";
 var raw=File.ReadAllBytes(originalPath);
 raw[record+3]|=32;
 File.WriteAllBytes(path,raw);
 using(var unsupported=new CacheBrowser(path,default)){
  b=unsupported;
  try{unsupported.Scan([Target()],EScanLevel.Level2,default);throw new Exception("lost extension flags");}catch(InvalidDataException){}
 }
 Check(raw.SequenceEqual(File.ReadAllBytes(path)),"flags changed");
 path=Settings.rvSettings.CacheFile=originalPath;
 using var changed=new CacheBrowser(path,default);
 File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddMinutes(-1));
 try{changed.ReadPage(changed.Root,0,default);throw new Exception("missed change");}catch(IOException){}
 Console.WriteLine("scan, backup, cancel, stale, decline, repair, siblings and normal reload passed");
}finally{
 Environment.CurrentDirectory=previous;
 temp.Delete(recursive:true);
}
class CancelOnSave(CancellationTokenSource c): IProgress<string>{
 public void Report(string s){Console.WriteLine(s);if(s.StartsWith("Checking the replacement"))c.Cancel();}
}
