#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using System.Diagnostics;
var clock=Stopwatch.StartNew();
var cwd=Environment.CurrentDirectory;
var tmp=Directory.CreateTempSubdirectory("desktop-large-");
try{
 Environment.CurrentDirectory=tmp.FullName;
 Settings.rvSettings=Settings.SetDefaults(out _);
 var path=Settings.rvSettings.CacheFile;
 RepairStatus.InitStatusCheck();
 DB.Read(new ThreadWorker(null));
 var rom=DB.DirRoot.Child(0);var ts=DB.DirRoot.Child(1);
 Directory.CreateDirectory(rom.FullName);Directory.CreateDirectory(ts.FullName);
 int n=5000;
 for(int i=0;i<n;i++) File.WriteAllBytes(Path.Combine(ts.FullName,$"s{i:D6}.bin"),BitConverter.GetBytes(i));
 FileScanning.EScanLevel=EScanLevel.Level2;
 new ThreadWorker(FileScanning.ScanFiles).Start();
 if(ts.ChildCount!=n)throw new Exception("source scan");
 for(int i=0;i<n;i++){
   var source=ts.Child(i);
   var f=new RvFile(FileType.File){Name=$"target{i:D6}.bin",Size=source.Size,CRC=source.CRC};
   f.FileStatusSet(FileStatus.CRCFromDAT|FileStatus.SizeFromDAT);f.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
   rom.ChildAdd(f,i);
 }
 int member=10000;
 using(var w=new BinaryWriter(new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None,1048576))){
  void Header(FileType type,string name,int children, DatStatus dat,bool tree=false,bool top=false){
    if(!top)w.Write((byte)type);
    w.Write((uint)((1<<18)|(tree?1<<14:0)));
    w.Write(name);w.Write("");w.Write(0L);w.Write((byte)dat);w.Write((byte)GotStatus.Got);
    if(type==FileType.Zip){w.Write((byte)0);w.Write((byte)0);}
    if(tree)new RvTreeRow().Write(w);
    w.Write(children);
  }
  string[] names=Enumerable.Range(0,1000).Select(i=>"contents/file123456789012345678901234567890123456789012345"+i.ToString("D4")+".bin").ToArray();
  void Branch(RvFile node,int sets){
    Header(FileType.Dir,node.Name,n+sets,node.DatStatus,true);
    for(int i=0;i<n;i++){w.Write((byte)FileType.File);node.Child(i).Write(w);}
    var entry=new RvFile(FileType.FileZip){Name="contents/file123456789012345678901234567890123456789012345.bin",Size=2048,CRC=new byte[4],SHA1=new byte[20],MD5=new byte[16]};
    entry.SetDatGotStatus(node.DatStatus,GotStatus.Got);
    for(int z=0;z<sets;z++){
      Header(FileType.Zip,"Z"+z.ToString("D6"),1000,node.DatStatus);
      for(int j=0;j<1000;j++){
        entry.Name=names[j];BitConverter.TryWriteBytes(entry.CRC,member++);
        w.Write((byte)FileType.FileZip);entry.Write(w);
      }
      w.Write(0u);
    }
    w.Write(0u);
  }
  w.Write(3);Header(FileType.Dir,"",2,DatStatus.InDatCollect,true,true);
  Branch(rom,69490);Branch(ts,5890);w.Write(0u);w.Write(0x15a600dda7UL);
 }
 DB.DirRoot=null;
 void Show(string msg)=>Console.WriteLine($"{clock.Elapsed} {msg} peak {Process.GetCurrentProcess().PeakWorkingSet64:N0}");
 Show($"Generated {new FileInfo(path).Length} bytes");
 DB.ReadForDesktop(new ThreadWorker(null));
 Show("Desktop tree indexed");
 if(DB.DirRoot.Child(0).Child(n).Child(999).Size!=2048)throw new Exception("page");
 void Run(WorkerStart start){
    var w=new ThreadWorker(start){wReport=m=>{if(m is bgwShowError e)Console.WriteLine(e.error);}};
    w.Start();
    if(w.CancellationPending)throw new Exception("worker failed");
 }
 Run(RomVaultCore.FindFix.FindFixes.ScanFiles);
 if(DB.DirRoot.DirStatus.CountCanBeFixed()!=n) throw new Exception("wrong fix count "+DB.DirRoot.DirStatus.CountCanBeFixed());
 Show("Plan visible");
 Run(RomVaultCore.FixFile.Fix.PerformFixes);
 if(DB.DirRoot.DirStatus.CountCorrect()+DB.DirRoot.DirStatus.CountInToSort()!=75385000)throw new Exception("wrong file totals");
 if(DB.DirRoot.Child(0).Child(n).Child(999).Size!=2048)throw new Exception("reopened page");
 for(int i=0;i<n;i++){
  if(!File.ReadAllBytes(Path.Combine(rom.FullName,$"target{i:D6}.bin")).SequenceEqual(BitConverter.GetBytes(i)))throw new Exception("bytes");
 }
 if(Directory.GetFiles(ts.FullName).Length!=0||!File.Exists(path+"Backup")||Directory.GetFiles(".","*.index").Length!=0||Directory.GetFiles(".","*.edits").Length!=0)throw new Exception("cleanup");
 Show("Verified all 5000 repaired files, cache totals, backup and scratch cleanup");
}finally{Environment.CurrentDirectory=cwd;tmp.Delete(true);}
