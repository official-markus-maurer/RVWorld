#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using System.Diagnostics;
using System.IO.Compression;
var previous=Environment.CurrentDirectory;
var temp=Directory.CreateTempSubdirectory();
var sw=Stopwatch.StartNew();
try{
 Environment.CurrentDirectory=temp.FullName;
 Settings.rvSettings=Settings.SetDefaults(out _);
 string path=Settings.rvSettings.CacheFile;
 RepairStatus.InitStatusCheck();
 DB.Read(new ThreadWorker(null));
 var rom=DB.DirRoot.Child(0);var ts=DB.DirRoot.Child(1);
 Directory.CreateDirectory(rom.FullName);Directory.CreateDirectory(ts.FullName);
 int n=9000;
 for(int i=0;i<1;i++) File.WriteAllBytes(Path.Combine(ts.FullName,$"s{i:D6}.bin"),BitConverter.GetBytes(i));
 var scan=new ThreadWorker(FileScanning.ScanFiles);
 FileScanning.EScanLevel=EScanLevel.Level2;scan.Start();
 if(ts.ChildCount!=1)throw new Exception("source scan");
 for(int i=0;i<n;i++){
   var source=ts.Child(0);
   var f=new RvFile(FileType.File){Name=$"target{i:D6}.bin",Size=source.Size,CRC=source.CRC};
   f.FileStatusSet(FileStatus.CRCFromDAT|FileStatus.SizeFromDAT);f.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
   rom.ChildAdd(f,i);
 }
 var nested=new RvFile(FileType.Dir){Tree=new RvTreeRow(),DatStatus=DatStatus.InDatCollect, Name="Library"};rom.ChildAdd(nested);
 for(int i=0;i<100000;i++){
   var x=new RvFile(FileType.File){Name=$"unrelated{i:D7}.bin",Size=18,CRC=BitConverter.GetBytes(i+80000)};
   x.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);nested.ChildAdd(x,i);
 }
 var ts2=new RvFile(FileType.Dir){DatStatus=DatStatus.InToSort,Name="Other",GotStatus=GotStatus.Got};
 ts.ChildAdd(ts2);
 for(int i=0;i<100000;i++){
   var x=new RvFile(FileType.File){Name=$"spare{i:D7}.bin",Size=88,CRC=BitConverter.GetBytes(i+500000)};
   x.SetDatGotStatus(DatStatus.InToSort,GotStatus.Got);ts2.ChildAdd(x,i);
 }
 DB.Write();DB.DirRoot=null;
 var original=File.ReadAllBytes(path);
 using var b=new CacheBrowser(path,default);
 bool stopped=false;
 try{b.FindAndFix([b.ReadPage(b.Root,0,default)[0]],_=>throw new Exception("bad cancel"),new CancellationToken(true));}
 catch(OperationCanceledException){stopped=true;}
 if(!stopped)throw new Exception();
 Console.WriteLine("before "+sw.Elapsed);
 using var updated=b.FindAndFix([b.ReadPage(b.Root,0,default)[0]],s=>{Console.WriteLine(s);return true;},default);
 if(!File.ReadAllBytes(path+"Backup").SequenceEqual(original))throw new Exception("backup");
 for(int i=0;i<n;i++){
   if(!File.ReadAllBytes(Path.Combine(rom.FullName,$"target{i:D6}.bin")).SequenceEqual(BitConverter.GetBytes(0)))throw new Exception("contents");
 }
 if(Directory.GetFiles(".","*.index").Length!=0||Directory.GetFiles(".","*.edits").Length!=0) throw new Exception("leftovers");
 DB.Read(new ThreadWorker(null));
 if(DB.DirRoot.Child(0).ChildCount!=n+1 || DB.DirRoot.Child(0).Child(0).ChildCount!=100000 || DB.DirRoot.Child(1).ChildCount!=1 || DB.DirRoot.Child(1).Child(0).ChildCount!=100000 || updated.Root.Present!=100000+n) throw new Exception("wrong reload counts "+DB.DirRoot.Child(0).ChildCount+" "+DB.DirRoot.Child(1).ChildCount+" "+updated.Root.Present);
 Console.WriteLine("Repaired and verified "+n+" loose files in "+sw.Elapsed+" peak "+Process.GetCurrentProcess().PeakWorkingSet64);
}finally{Environment.CurrentDirectory=previous;temp.Delete(true);}
