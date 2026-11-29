using System.Text.RegularExpressions;

namespace Konaki.Marketplace.Infrastructure;

public interface IObjectStorage
{
    Task WriteAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellation);
    Stream Open(string key);
    Task RemoveAsync(string key, CancellationToken cancellation);
}

public sealed partial class FileObjectStorage(string root) : IObjectStorage
{
    private readonly string directory = Path.GetFullPath(root);

    public async Task WriteAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellation)
    {
        Directory.CreateDirectory(directory);
        var destination = Resolve(key);
        var partial = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous))
                await stream.WriteAsync(content, cancellation);
            File.Move(partial, destination);
        }
        finally { File.Delete(partial); }
    }

    public Stream Open(string key) => new FileStream(Resolve(key), FileMode.Open, FileAccess.Read,
        FileShare.Read | FileShare.Delete, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);

    public Task RemoveAsync(string key, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        File.Delete(Resolve(key));
        return Task.CompletedTask;
    }

    private string Resolve(string key)
    {
        if (!ObjectKey().IsMatch(key)) throw new ArgumentException("Invalid object key.", nameof(key));
        return Path.Combine(directory, key);
    }

    [GeneratedRegex(@"\A[a-f0-9]{32}-(?:full|thumb)\.webp\z", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectKey();
}
