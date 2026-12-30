using System;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class WindowsComponents {
    public sealed class Part {
        public string url {get;set;}
        public string sha256 {get;set;}
        public long size {get;set;}
    }
    public static void Download(string root, Action<int,string> progress) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
        var items=new JavaScriptSerializer().Deserialize<Dictionary<string,Part>>(File.ReadAllText(Path.Combine(root,"microsoft.json")));
        int index=0;
        using(var client=new WebClient()){
            foreach(var pair in items){
                var info=pair.Value;
                var uri=new Uri(info.url);
                if(uri.Scheme!="https" || uri.Host!="download.visualstudio.microsoft.com" || Path.GetFileName(pair.Key)!=pair.Key)
                    throw new InvalidDataException("Unexpected Microsoft component source.");
                var dest=Path.Combine(root,pair.Key);
                progress(7+index,"Getting Microsoft build components   "+(++index)+" / "+items.Count);
                for(int attempt=0;;attempt++){
                    try{
                        client.DownloadFile(uri,dest);
                        using(var f=File.OpenRead(dest)){
                            if(f.Length!=info.size || Engine.Hash(f)!=info.sha256)
                                throw new InvalidDataException("The Microsoft component failed verification. Download it again.");
                        }
                        break;
                    }catch(WebException e){
                        if(attempt==2)throw new IOException("Cannot download the Microsoft build components. Check your internet connection and try again.",e);
                        System.Threading.Thread.Sleep(1200);
                    }
                }
            }
        }
    }
}
