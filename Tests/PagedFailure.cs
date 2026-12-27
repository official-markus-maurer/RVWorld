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
 optional.Tree.SetChecked(RvTreeRow.TreeSelect.UnSelected,true);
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
 DB.ReadForDesktop(new ThreadWorker(null));
 void Run(WorkerStart start,bool fail=false,bool cancel=false){
   var w=new ThreadWorker(start);
   w.wReport=m=>{
     if(cancel && m is bgwText t && t.Text.StartsWith("Checking the replacement"))w.Cancel();
     if(m is bgwShowError e)Console.WriteLine(e.error);
   };
   w.Start();
   Check(w.CancellationPending==(fail||cancel),"unexpected result for "+start.Method);
 }
 FileScanning.EScanLevel=EScanLevel.Level2;
 Run(FileScanning.ScanFiles,cancel:true);
 Check(!File.Exists(path+"Backup")&&orig.SequenceEqual(File.ReadAllBytes(path)),"cancelled cache modified");
 Check(Directory.GetFiles(".","*.tmp").Length==0,"cleanup");
 Run(FileScanning.ScanFiles);
 Check(orig.SequenceEqual(File.ReadAllBytes(path+"Backup")),"save no backup");
 Check(DB.DirRoot.Child(1).ChildCount==1,"ToSort didn't scan");
 var scan=File.ReadAllBytes(path);
 using(var held=File.Open(path+".paged.lock",FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   Run(FileScanning.ScanFiles,fail:true);
 }
 File.Delete(path+".paged.lock");
 Check(scan.SequenceEqual(File.ReadAllBytes(path)),"concurrent change");
 Run(RomVaultCore.FindFix.FindFixes.ScanFiles);
 Check(DB.DirRoot.DirStatus.CountCanBeFixed()==1&&scan.SequenceEqual(File.ReadAllBytes(path))&&!File.Exists(dest)&&File.Exists(source),"preview");
 File.Delete(source);
 Run(RomVaultCore.FixFile.Fix.PerformFixes,fail:true);
 Check(scan.SequenceEqual(File.ReadAllBytes(path))&&!File.Exists(dest),"failed repair altered cache");
 Check(Directory.GetFiles(".","*.tmp").Length==0,"staging");
 DB.Read(new ThreadWorker(null));
 var p=DB.DirRoot.Child(0).Child(0);
 Check(p.Child(1).ChildCount==2000&&DB.DirRoot.Child(0).Child(1).ChildCount==1,"siblings");
 Check(p.Child(0).Dat!=null&&p.Child(0).Child(0).Dat==p.Child(0).Dat,"dat link");
 Console.WriteLine("Scan, cancellation, preview, backup, repair outcome and reload verified");
}finally{
 Environment.CurrentDirectory=previous;
 temp.Delete(recursive:true);
}
