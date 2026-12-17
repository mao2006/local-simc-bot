using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SimCBot {
    internal sealed partial class Desktop {
        CancellationTokenSource probe;
        string probeRevision="";
        HashSet<string> probeFailures;
        bool ProbeFailed(string key){
            return probeFailures!=null&&probeFailures.Contains(key)&&!(KnownRevision&&DefaultUnavailable(key));
        }
        string ProbeFile {get{return Here("cache","spec-"+current+".tsv");}}
        void LoadProbe(){
            probeRevision=current;probeFailures=null;
            if(current.Length!=40||!File.Exists(ProbeFile))return;
            try{
                var lines=File.ReadAllLines(ProbeFile,utf8);
                if(lines.Length!=library.Length)return;
                var failures=new HashSet<string>();
                for(int i=0;i<lines.Length;i++){
                    string key=library[i][0]+"_"+library[i][1];
                    if(lines[i]==key+"\tfailed")failures.Add(key);
                    else if(lines[i]!=key+"\tok")return;
                }
                probeFailures=failures;
                if(probe==null)Text("ProbeStatus").Text="本机复测 "+(lines.Length-failures.Count)+" / "+lines.Length+" 通过　·　"+File.GetLastWriteTime(ProbeFile).ToString("yyyy-MM-dd HH:mm");
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        async void ProbeExamples(){
            if(probe!=null){probe.Cancel();return;}
            if(checking||updating||job!=null||current.Length!=40)return;
            string sha=current,version=Text("PTRBuild").Text;
            var status=Text("ProbeStatus");
            var log=new List<string>();
            int passed=0;
            probe=new CancellationTokenSource();
            var token=probe.Token;
            RefreshButtons();Btn("Probe").Content="停止复测";
            string dir=Here("cache","probe-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(dir);
                foreach(var x in library){
                    token.ThrowIfCancellationRequested();
                    string key=x[0]+"_"+x[1];
                    status.Text="正在复测 "+(log.Count+1)+" / "+library.Length+"   ·   "+x[3]+x[2];
                    if(!Regex.IsMatch(key,@"\A[a-z_]+\z"))throw new InvalidDataException();
                    string path=Here("examples",key+"_PTR.simc");
                    if(!File.Exists(path))path=Here("examples",x[4]);
                    var s=new RunSpec{Root=root,Revision=sha,Profile=File.ReadAllText(path,utf8),Mode="PTR",
                        Tool="Quick",Style="Patchwerk",Targets=1,Seconds=120,Iterations=50,Threads=1,Tier="auto"};
                    bool success=false;
                    using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
                        limit.CancelAfter(TimeSpan.FromSeconds(30));
                        try{success=await Task.Run(()=>Simulation.Probe(s,dir,version,limit.Token));}
                        catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
                        catch(InvalidOperationException){}
                        catch(ArgumentException){}
                        catch(InvalidDataException){}
                    }
                    log.Add(key+(success?"\tok":"\tfailed"));
                    if(success)passed++;
                }
                token.ThrowIfCancellationRequested();
                if(current!=sha||passed==0)throw new IOException();
                string temp=Path.Combine(dir,"result.tmp");
                File.WriteAllLines(temp,log,utf8);
                if(File.Exists(ProbeFile))File.Replace(temp,ProbeFile,null);else File.Move(temp,ProbeFile);
                CatalogStatus();SampleNote();ProfileStatus(Planner.Normalize(profile.Text));
                if(job==null&&last==null)ClearResult();
                status.Text="复测完成　"+passed+" / "+library.Length+" 通过。仅代表单目标站桩示例可运行。";
            }catch(OperationCanceledException){status.Text="已停止复测，保留原状态。";}
            catch(Exception){status.Text="复测未完成，原状态已保留。请检查内核、示例文件及本地目录写入权限。";}
            finally{
                try{
                    foreach(string file in new[]{"report.json","run.simc","log.txt","result.tmp"})File.Delete(Path.Combine(dir,file));
                    Directory.Delete(dir,false);
                }catch(IOException){}catch(UnauthorizedAccessException){}
                probe.Dispose();probe=null;
                Btn("Probe").Content="复测专精示例";RefreshButtons();
                if(closing&&job==null)Window.Close();
            }
        }
    }
}
