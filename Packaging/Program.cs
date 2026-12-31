using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

const string keyName = "QoLster.Release.v1";
var pub = Path.GetFullPath("UpdatePublic.key");
if (args is ["init"])
{
    if (File.Exists(pub)) throw new Exception("Public key already exists.");
    using var key = CngKey.Exists(keyName) ? CngKey.Open(keyName) :
        CngKey.Create(CngAlgorithm.ECDsaP256, keyName, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.None });
    using var ec = new ECDsaCng(key);
    File.WriteAllBytes(pub, ec.ExportSubjectPublicKeyInfo());
    return;
}
using var signer = new ECDsaCng(CngKey.Open(keyName));
if (!signer.ExportSubjectPublicKeyInfo().SequenceEqual(File.ReadAllBytes(pub)))
    throw new InvalidOperationException("Release signing key mismatch.");
var root = Path.GetFullPath(args[0]);
var version = ReleaseVersion.Parse(args[1]).ToString();
// Only ship the bundle and the compatibility DLL, never stale publish output.
bool lite = args.Length > 3 && bool.TryParse(args[3], out var flag) && flag;
string[] names = lite ? [UpdatePackage.Exe] : [UpdatePackage.Exe, "QoLster.dll"];
var files = names
    .ToDictionary(name => name, name => UpdatePackage.Hash(UpdatePackage.At(root, name)));
var manifest = new UpdatePackage(version,files,lite);
var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest);
var sig = signer.SignData(bytes,HashAlgorithmName.SHA256);
File.WriteAllBytes(Path.Combine(root,UpdatePackage.Index),bytes);
File.WriteAllBytes(Path.Combine(root,UpdatePackage.Signature),sig);
var output = args.Length > 2 ? args[2] : "Updates";
Directory.CreateDirectory(output);
var product = Path.GetFileNameWithoutExtension(UpdatePackage.Exe) + (lite ? "-Lite" : "");
var zip = Path.GetFullPath($"{output}/{product}-{version}-win-x64.zip");
manifest.Archive(root,zip);
Console.WriteLine($"Signed update: {zip}");

// Extra notices are only for manual installs. The legacy updater requires an exact entry count.
var install = Path.GetFullPath($"{output}/{product}-{version}-windows-x64.zip");
var temp = install + "." + Guid.NewGuid().ToString("N") + ".tmp";
try
{
    File.Copy(zip, temp);
    using (var archive = ZipFile.Open(temp, ZipArchiveMode.Update))
    {
        foreach (var file in new[] { "LICENSE", "YamlDotNet-LICENSE.txt",
            "licenses/netcore/LICENSE.TXT", "licenses/netcore/THIRD-PARTY-NOTICES.TXT", "licenses/windowsdesktop/LICENSE" })
            if (!lite || !file.StartsWith("licenses/"))
                archive.CreateEntryFromFile(file, file.StartsWith("licenses/") ? file : "licenses/" + file);
    }
    File.Move(temp, install, true);
}
finally { File.Delete(temp); }
Console.WriteLine($"Install ZIP: {install}");

