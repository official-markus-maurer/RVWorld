#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using System.IO.Compression;
using Compress.StructuredZip;
var prev=Environment.CurrentDirectory;
var tmp=Directory.CreateTempSubdirectory();
try{
 Environment.CurrentDirectory=tmp.FullName;
 Settings.rvSettings=Settings.SetDefaults(out _);
 string path=Settings.rvSettings.CacheFile;
 RepairStatus.InitStatusCheck();
 DB.Read(new ThreadWorker(null));
 var rom=DB.DirRoot.Child(0);var ts=DB.DirRoot.Child(1);
 Directory.CreateDirectory(rom.FullName);Directory.CreateDirectory(ts.FullName);
 using(var zip=ZipFile.Open(Path.Combine(ts.FullName,"drop.zip"),ZipArchiveMode.Create)){
    for(int i=1;i<=5;i++){using var e=zip.CreateEntry("in"+i).Open();e.Write(BitConverter.GetBytes(i));}
 }
 FileScanning.EScanLevel=EScanLevel.Level2;
 new ThreadWorker(FileScanning.ScanFiles).Start();
 if(ts.Child(0).ChildCount!=5)throw new Exception("zip scan");
 var game=new RvFile(FileType.Zip){Name="Fixed",Game=new RvGame("Fixed"),DatStatus=DatStatus.InDatCollect};
 game.SetZipDatStruct(ZipStructure.ZipTrrnt,true);
 rom.ChildAdd(game);
 for(int i=1;i<=4;i++){
   var source=ts.Child(0).Child(i-1);
   var f=new RvFile(FileType.FileZip){Name=$"out{i}.bin",Size=source.Size,CRC=source.CRC};
   f.FileStatusSet(FileStatus.CRCFromDAT|FileStatus.SizeFromDAT);f.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
   game.ChildAdd(f);
 }
 DB.Write();DB.DirRoot=null;
 DB.ReadForDesktop(new ThreadWorker(null));
 void Run(WorkerStart start){
    var w=new ThreadWorker(start){wReport=m=>{if(m is bgwShowError e)Console.WriteLine(e.error);}};
    w.Start();
    if(w.CancellationPending)throw new Exception("worker failed");
 }
 Run(RomVaultCore.FindFix.FindFixes.ScanFiles);
 if(DB.DirRoot.DirStatus.CountCanBeFixed()!=4) throw new Exception("wrong fix count "+DB.DirRoot.DirStatus.CountCanBeFixed());
 Run(RomVaultCore.FixFile.Fix.PerformFixes);
 using(var actual=ZipFile.OpenRead(game.FullName)){
   if(actual.Entries.Count!=4)throw new Exception("wrong count");
   for(int i=1;i<=4;i++){
     using var r=new BinaryReader(actual.GetEntry("out"+i+".bin").Open());
     if(r.ReadInt32()!=i)throw new Exception("wrong data");
   }
 }
 using(var left=ZipFile.OpenRead(Path.Combine(ts.FullName,"drop.zip"))){
    if(left.Entries.Count!=1||left.Entries[0].Name!="in5")throw new Exception("archive remainder");
 }
 DB.Read(new ThreadWorker(null));
 if(DB.DirRoot.Child(0).Child(0).ChildCount!=4||DB.DirRoot.Child(1).Child(0).ChildCount!=1)throw new Exception("zip reload");
 Console.WriteLine("Zip source, partial cleanup, rebuilding target and normal reload passed");
}finally{Environment.CurrentDirectory=prev;tmp.Delete(true);}
