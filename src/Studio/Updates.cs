using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Sakura.Application;

namespace Sakura.Studio
{
    // Only the installed Studio contacts GitHub. The renderer never loads
    // this code. An update is downloaded only after an explicit user action.
    [DataContract]
    sealed class Updates
    {
        const string Repo = "devgugga/sakura-wallpaper";
        const string FileName = "Sakura-Setup.exe";
        const int MaxBytes = 64*1024*1024;
        [DataMember(Name="tag_name",IsRequired=true)] public string Tag { get; set; }
        [DataMember(Name="draft",IsRequired=true)] bool draft { get; set; }
        [DataMember(Name="prerelease",IsRequired=true)] bool preview { get; set; }
        [DataMember(Name="assets",IsRequired=true)] Asset[] assets { get; set; }
        [DataContract]
        sealed class Asset
        {
            [DataMember(Name="name")] public string Name { get; set; }
            [DataMember(Name="size")] public long Size { get; set; }
            [DataMember(Name="digest")] public string Digest { get; set; }
        }
        Asset installer;
        static HttpClient Client(int max)
        {
            // The legacy csc build has no app.config. Select TLS 1.2 explicitly for GitHub.
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false });
            client.Timeout=TimeSpan.FromSeconds(max==MaxBytes ? 90 : 12);
            client.MaxResponseContentBufferSize=max;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Sakura-Studio/"+Install.Version);
            return client;
        }

        static Updates Parse(Stream stream)
        {
            var release=(Updates)new DataContractJsonSerializer(typeof(Updates)).ReadObject(stream);
            Version version;
            if (release==null || release.draft || release.preview || string.IsNullOrEmpty(release.Tag)
                || !Version.TryParse(release.Tag.Substring(1),out version) || version.Build<0
                || version.Revision>=0 || release.Tag!="v"+version)
                throw new InvalidDataException(Ui.Network);
            if (version<=new Version(Install.Version)) return null;
            release.installer=Array.Find(release.assets,a=>a.Name==FileName);
            var item=release.installer;
            if (item==null || item.Size<1 || item.Size>MaxBytes || item.Digest==null ||
                !item.Digest.StartsWith("sha256:",StringComparison.Ordinal) || item.Digest.Length!=71)
                throw new InvalidDataException(Ui.Network);
            return release;
        }

        public static async Task<Updates> Latest()
        {
            using (var client=Client(1024*1024))
            {
                var bytes=await client.GetByteArrayAsync("https://api.github.com/repos/"+Repo+"/releases/latest");
                using (var stream=new MemoryStream(bytes)) return Parse(stream);
            }
        }

        void Verify(byte[] bytes)
        {
            using (var hash=SHA256.Create())
            {
                string digest=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
                if (bytes.LongLength!=installer.Size || "sha256:"+digest!=installer.Digest)
                    throw new InvalidDataException(Ui.Network);
            }
        }

        public async Task<string> Download()
        {
            var url="https://github.com/"+Repo+"/releases/download/"+Tag+"/"+FileName;
            using (var client=Client(MaxBytes))
            using (var first=await client.GetAsync(url))
            {
                byte[] bytes;
                if (first.IsSuccessStatusCode) bytes=await first.Content.ReadAsByteArrayAsync();
                else
                {
                    var cdn=first.Headers.Location;
                    if (cdn==null || !cdn.IsAbsoluteUri || cdn.Scheme!="https" || !cdn.IsDefaultPort ||
                        (cdn.Host!="release-assets.githubusercontent.com" && cdn.Host!="objects.githubusercontent.com"))
                        throw new InvalidDataException(Ui.Network);
                    bytes=await client.GetByteArrayAsync(cdn);
                }
                Verify(bytes);
                var path=Path.Combine(Path.GetTempPath(),"Sakura-"+Guid.NewGuid().ToString("N")+".exe");
                using (var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    file.Write(bytes,0,bytes.Length);
                return path;
            }
        }

        public static void Check()
        {
            var payload=System.Text.Encoding.UTF8.GetBytes("abc");
            var digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
            Func<string,Updates> read=tag=>{
                string json="{\"draft\":false,\"prerelease\":false,\"tag_name\":\""+tag+
                    "\",\"assets\":[{\"name\":\""+FileName+"\",\"size\":3,\"digest\":\""+digest+"\"}]}";
                using (var input=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))) return Parse(input);
            };
            if (read("v"+Install.Version)!=null || read("v0.1.0")!=null) throw new Exception("Version check failed.");
            var newer=read("v99.0.0");
            newer.Verify(payload);
            payload[0]++;
            try { newer.Verify(payload); }
            catch (InvalidDataException) { return; }
            throw new Exception("Invalid digest accepted.");
        }
    }
}
