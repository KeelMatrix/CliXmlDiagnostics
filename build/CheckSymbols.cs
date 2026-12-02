#:property PublishAot=false
#:property RestorePackagesWithLockFile=false
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using var package = ZipFile.OpenRead(args[0]);
using var symbols = ZipFile.OpenRead(args[1]);
foreach (string asset in args.Skip(2))
{
    using var assemblyStream = OpenEntry(package, asset + ".dll");
    using var pe = new PEReader(assemblyStream);
    var entry = pe.ReadDebugDirectory().Single(e => e.Type == DebugDirectoryEntryType.CodeView);
    var codeView = pe.ReadCodeViewDebugDirectoryData(entry);

    using var symbolStream = OpenEntry(symbols, asset + ".pdb");
    using var provider = MetadataReaderProvider.FromPortablePdbStream(symbolStream);
    var pdbId = new BlobContentId(provider.GetMetadataReader().DebugMetadataHeader!.Id);
    if (!entry.IsPortableCodeView || codeView.Age != 1 || codeView.Guid != pdbId.Guid || entry.Stamp != pdbId.Stamp)
        throw new InvalidDataException("Portable PDB does not match " + asset);
}

static MemoryStream OpenEntry(ZipArchive archive, string name)
{
    using var entry = archive.GetEntry(name)!.Open();
    var buffer = new MemoryStream();
    entry.CopyTo(buffer);
    buffer.Position = 0;
    return buffer;
}
