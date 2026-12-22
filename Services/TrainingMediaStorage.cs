using System.Text.RegularExpressions;

namespace WorkforceManagement.Api.Services;

public sealed class TrainingMediaStorage
{
    private readonly string _root;
    public TrainingMediaStorage(IConfiguration configuration, IWebHostEnvironment env)
    {
        var webRoot=Path.GetFullPath(env.WebRootPath ?? Path.Combine(env.ContentRootPath,"wwwroot"));
        _root=Path.GetFullPath(configuration["TrainingMedia:StorageRoot"] ?? Path.Combine(webRoot,"uploads","training"));
    }
    public string PathFor(string key)
    {
        if(!Regex.IsMatch(key,"^[a-f0-9]{32}\\.(jpg|png|webp|mp4)$")) throw new InvalidOperationException("Invalid stored media key.");
        return Path.Combine(_root,key);
    }
    public async Task Write(string key,byte[] bytes)
    {
        Directory.CreateDirectory(_root);
        await using var stream=new FileStream(PathFor(key),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        await stream.WriteAsync(bytes);
    }
}
