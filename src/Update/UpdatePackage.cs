using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

internal sealed record UpdatePackage(string Version, Dictionary<string,string> Files, bool Lite = false)
{
    public const string Index = "QoLster.update.json", Signature = "QoLster.update.sig";
    public const string Exe = "QoLster.exe";
    public IEnumerable<string> Names() => Files.Keys.Append(Index).Append(Signature);
    public static string At(string root, string name)
    {
        if (name != Index && name != Signature &&
            !Regex.IsMatch(name, @"\A(?:[a-z]{2}(?:-[A-Za-z]{2,4})?/)?[A-Za-z0-9_+.-]+\.(?:dll|exe|json)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("更新対象外のファイルです: " + name);
        string path = Path.Combine(root, name);
        foreach (var p in new[]{Path.GetDirectoryName(path), path})
            if ((Directory.Exists(p) || File.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("リンク経由で更新できません: " + p);
        return path;
    }
    public static string Hash(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }
    static UpdatePackage Read(byte[] json, byte[] sig)
    {
        using var key = ECDsa.Create();
        using var stream = typeof(UpdatePackage).Assembly.GetManifestResourceStream("UpdatePublic.key");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        key.ImportSubjectPublicKeyInfo(buffer.ToArray(), out _);
        if (!key.VerifyData(json,sig,HashAlgorithmName.SHA256))
            throw new InvalidDataException("更新パッケージの署名が一致しません。");
        var p = JsonSerializer.Deserialize<UpdatePackage>(json);
        if (!ReleaseVersion.TryParse(p.Version,out _) || !p.Files.ContainsKey(Exe) ||
            (p.Lite ? p.Files.Count != 1 : !p.Files.ContainsKey("QoLster.dll")) || p.Names().Distinct(StringComparer.OrdinalIgnoreCase).Count()!=p.Files.Count+2)
            throw new InvalidDataException("このアプリの更新ファイルではありません。");
        return p;
    }
    public static UpdatePackage Installed(string root) =>
        Read(File.ReadAllBytes(At(root,Index)),File.ReadAllBytes(At(root,Signature)));

    static byte[] Small(ZipArchive zip,string name)
    {
        var entry = zip.GetEntry(name);
        if (entry == null || entry.Length > 1024*1024)
            throw new InvalidDataException("更新用の署名またはファイル一覧がありません。");
        using var input = entry.Open();
        var result = new byte[entry.Length];
        input.ReadExactly(result);
        return result;
    }
    public static UpdatePackage Inspect(ZipArchive zip)
    {
        var p = Read(Small(zip,Index),Small(zip,Signature));
        if (zip.Entries.Count != p.Files.Count+2 || zip.Entries.Sum(x=>x.Length)>512L*1024*1024 ||
            p.Names().Any(x=>zip.GetEntry(x)==null))
            throw new InvalidDataException("ZIP の構成が正しくありません。");
        return p;
    }
    public void Check(string root)
    {
        foreach (var (name,hash) in Files)
            if (Hash(At(root,name)) != hash)
                throw new InvalidDataException("ファイルが変更または破損しています: " + name);
    }
    public static UpdatePackage Extract(string zipPath,string root)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var p = Inspect(zip);
        foreach (var name in p.Names())
        {
            var dest = At(root,name);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            zip.GetEntry(name).ExtractToFile(dest);
        }
        p.Check(root);
        return p;
    }
    public void Archive(string root,string destination)
    {
        var temp = destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp,ZipArchiveMode.Create))
                foreach (var name in Names())
                    zip.CreateEntryFromFile(At(root,name),name,CompressionLevel.Fastest);
            File.Move(temp,destination,true);
        }
        finally { File.Delete(temp); }
    }
}
