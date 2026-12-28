using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
using Windows.Storage.Streams;
using System.Runtime.InteropServices.WindowsRuntime;

internal static class BackupFile {
    // v1: fixed marker, salt, nonce, tag and ciphertext. No personal metadata in the header.
    static readonly byte[] Marker=Encoding.ASCII.GetBytes("PBBOOK01");
    const int SaltSize=16,NonceSize=12,TagSize=16,MaxBytes=16*1024*1024;
    const uint Iterations=600000;
    static CryptographicKey Derive(string phrase,IBuffer salt){
        var bytes=Encoding.UTF8.GetBytes(phrase);
        try{
            var provider=KeyDerivationAlgorithmProvider.OpenAlgorithm(KeyDerivationAlgorithmNames.Pbkdf2Sha256);
            var key=provider.CreateKey(bytes.AsBuffer());
            var options=KeyDerivationParameters.BuildForPbkdf2(salt,Iterations);
            var bits=CryptographicEngine.DeriveKeyMaterial(key,options,32);
            return SymmetricKeyAlgorithmProvider.OpenAlgorithm(SymmetricAlgorithmNames.AesGcm).CreateSymmetricKey(bits);
        }finally{Array.Clear(bytes,0,bytes.Length);}
    }
    static JavaScriptSerializer Codec(){
        return new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=16};
    }
    internal static void RequirePhrase(string value){
        if(String.IsNullOrWhiteSpace(value)||value.Length>256||value.Trim().Length<12)
            throw new ArgumentException("请使用至少 12 个字符的独立备份口令。");
    }
    internal static void Write(string path,string phrase,BackupData data){
        RequirePhrase(phrase);
        data.Validate();
        if(!String.Equals(Path.GetExtension(path),".pbbackup",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请保留 .pbbackup 后缀。");
        byte[] plain=Encoding.UTF8.GetBytes(Codec().Serialize(data));
        try{
            if(plain.Length>MaxBytes)throw new InvalidDataException();
            var salt=CryptographicBuffer.GenerateRandom(SaltSize);
            var nonce=CryptographicBuffer.GenerateRandom(NonceSize);
            var key=Derive(phrase,salt);
            var encrypted=CryptographicEngine.EncryptAndAuthenticate(key,plain.AsBuffer(),nonce,Marker.AsBuffer());
            var tag=encrypted.AuthenticationTag;
            if(tag.Length!=TagSize||encrypted.EncryptedData.Length!=plain.Length)throw new InvalidDataException();
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using(var writer=new BinaryWriter(file,Encoding.UTF8,true)){
                    writer.Write(Marker);writer.Write(salt.ToArray());writer.Write(nonce.ToArray());
                    writer.Write(tag.ToArray());writer.Write(encrypted.EncryptedData.ToArray());
                }
                file.Flush(true);
            }
        }finally{Array.Clear(plain,0,plain.Length);}
    }
    internal static BackupData Read(string path,string phrase){
        RequirePhrase(phrase);
        byte[] salt,nonce,tag,body;
        using(var reader=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))){
            long size=reader.BaseStream.Length-Marker.Length-SaltSize-NonceSize-TagSize;
            if(size<=0||size>MaxBytes||!reader.ReadBytes(Marker.Length).SequenceEqual(Marker))
                throw new InvalidDataException();
            salt=reader.ReadBytes(SaltSize);nonce=reader.ReadBytes(NonceSize);tag=reader.ReadBytes(TagSize);
            body=reader.ReadBytes((int)size);
            if(body.Length!=size)throw new InvalidDataException();
        }
        var key=Derive(phrase,salt.AsBuffer());
        var decoded=CryptographicEngine.DecryptAndAuthenticate(key,body.AsBuffer(),nonce.AsBuffer(),tag.AsBuffer(),Marker.AsBuffer());
        byte[] plain=decoded.ToArray();
        try{
            var data=Codec().Deserialize<BackupData>(new UTF8Encoding(false,true).GetString(plain));
            if(data==null)throw new InvalidDataException();
            data.Validate();
            return data;
        }finally{Array.Clear(plain,0,plain.Length);}
    }
}
internal sealed class BackupData {
    public DateTime Created;
    public List<Entry> Rows;
    internal string Description{get{return "仅资产资料 · 不含密码、API 密钥和备注";}}
    internal static BackupData Capture(IEnumerable<Entry> entries){
        var data=new BackupData{Created=DateTime.UtcNow,Rows=new List<Entry>()};
        foreach(var e in entries){
            // Explicit projection so future private fields cannot silently enter a portable copy.
            var row=new Entry{Id=e.Id,Kind=e.Kind,Name=e.Name,Host=e.Host,User=e.User,Port=e.Port,
                Role=e.Role,Provider=e.Provider,Due=e.Due,Price=e.Price,Cycle=e.Cycle,Auto=e.Auto,
                NoDue=e.NoDue,Hold=e.Hold,Archived=e.Archived,TailName=e.TailName,TailAddress=e.TailAddress,
                Portal=e.Portal,WebRoot=e.WebRoot,CertDb=e.CertDb,CertDomain=e.CertDomain,SourceId=e.SourceId,
                Exclude=e.Exclude,DockerEnabled=e.DockerEnabled,Container=e.Container,ImageName=e.ImageName,
                Detected=e.Detected,OverrideNeed=e.OverrideNeed,ProxyUrl=e.ProxyUrl,ManualUrl=e.ManualUrl};
            data.Rows.Add(row);
        }
        data.Validate();
        return data;
    }
    internal void Validate(){
        if(Rows==null||Rows.Count==0||Created==default(DateTime))throw new InvalidDataException();
        var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(var e in Rows){
            if(e==null||String.IsNullOrWhiteSpace(e.Name)||!System.Text.RegularExpressions.Regex.IsMatch(e.Id??"",@"\A[A-Za-z0-9_-]{1,64}\z")||
                !names.Add(e.Id)||!(e.Server||e.Account||e.Api||e.Kind=="证书")||
                e.Key!=null||e.Hosts!=null||e.Fingerprint!=null||e.HostPrint!=null||e.Certd!=null||
                e.Secret!=null||e.Notes!=null)throw new InvalidDataException();
            e.Away=false;e.ResetResult();
            e.Checked=e.LastSync=e.LastDockerRoute=e.ContainerState=null;
            if(e.Server){
                Book.Endpoint(e);
                var active=e.Copy();active.Archived=false;Book.ValidateSettings(active);
            }
            if(e.Kind=="证书"&&(!Book.ValidHost(e.Host)||e.Linked&&!Book.CertName(e.CertDomain)))
                throw new InvalidDataException();
            if(e.Api&&!String.IsNullOrEmpty(e.Host)){
                Uri uri;
                if(!Uri.TryCreate(e.Host,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!="")
                    throw new InvalidDataException();
            }
            if(e.Account&&!String.IsNullOrEmpty(e.Host)&&e.Host.IndexOfAny(new[]{'@','?','#'})>=0)throw new InvalidDataException();
            if(!String.IsNullOrEmpty(e.Due)&&!e.NoDue&&e.Days==int.MaxValue)throw new InvalidDataException();
        }
        var servers=new HashSet<string>(Rows.Where(x=>x.Server).Select(x=>x.Id),StringComparer.Ordinal);
        foreach(var e in Rows.Where(x=>!String.IsNullOrEmpty(x.SourceId)))
            if(!(e.Linked||e.Account)||!servers.Contains(e.SourceId))throw new InvalidDataException();
    }
}
