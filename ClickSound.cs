using MiniAudioEx.Core.StandardAPI;

namespace KOnClicker;

/// <summary>
/// Звук клика. Ищет файл в папке Sounds рядом с программой:
/// предпочитает click.wav / click.mp3 / click.ogg / click.flac, иначе берёт первый подходящий файл.
/// Любая ошибка аудио (нет файла, нет звуковой карты) не роняет игру — просто без звука.
/// </summary>
public sealed class ClickSound : IDisposable
{
    private static readonly string[] Extensions = { ".wav", ".mp3", ".ogg", ".flac" };

    private AudioSource? source;
    private AudioClip? clip;
    private bool initialized;

    public bool IsReady => source != null && clip != null;
    public string? FileName { get; private set; }

    public void Load(string soundsDir)
    {
        try
        {
            string? file = FindSound(soundsDir);
            if (file == null) return;

            AudioContext.Initialize(44100, 2);
            initialized = true;

            source = new AudioSource();
            clip = new AudioClip(file);
            FileName = Path.GetFileName(file);
        }
        catch
        {
            source = null;
            clip = null;
            FileName = null;
        }
    }

    public void Play()
    {
        if (source == null || clip == null) return;
        try { source.PlayOneShot(clip); } catch { /* без звука */ }
    }

    /// <summary>Нужно вызывать регулярно из главного потока.</summary>
    public void Update()
    {
        if (!initialized) return;
        try { AudioContext.Update(); } catch { }
    }

    public void Dispose()
    {
        if (!initialized) return;
        initialized = false;
        try { AudioContext.Deinitialize(); } catch { }
    }

    private static string? FindSound(string dir)
    {
        if (!Directory.Exists(dir)) return null;

        return Directory.EnumerateFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
            .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => Path.GetFileNameWithoutExtension(f).Equals("click", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(f => f)
            .FirstOrDefault();
    }
}
