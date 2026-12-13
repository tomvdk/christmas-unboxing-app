using System.Text.Json;
using System.Text.Json.Serialization;
using ExperienceDefinition = ChristmasBox.Models.Library.ExperienceDefinition;

namespace ChristmasBox.Services;

public sealed class ExperienceRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _path;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public ExperienceRepository(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _path = Path.Combine(directory, "experiences.json");
    }

    public async Task<IReadOnlyList<ExperienceDefinition>> LoadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return await ReadAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task SaveAsync(ExperienceDefinition experience)
    {
        ArgumentNullException.ThrowIfNull(experience);
        Validate(experience);
        await _lock.WaitAsync();
        try
        {
            var experiences = await ReadAsync();
            var index = experiences.FindIndex(item => item.Id == experience.Id);
            if (index < 0)
            {
                experiences.Add(experience);
            }
            else
            {
                experiences[index] = experience;
            }
            await WriteAsync(experiences);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        await _lock.WaitAsync();
        try
        {
            var experiences = await ReadAsync();
            if (experiences.RemoveAll(item => item.Id == id) == 0)
            {
                throw new InvalidOperationException("Dit verhaal bestaat niet meer.");
            }
            await WriteAsync(experiences);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<ExperienceDefinition>> ReadAsync()
    {
        if (!File.Exists(_path))
        {
            return [];
        }

        await using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        var experiences = await JsonSerializer.DeserializeAsync<List<ExperienceDefinition>>(stream, JsonOptions)
            ?? throw new InvalidDataException("Je verhalen konden niet worden geladen. De lijst is ongeldig. Probeer opnieuw.");
        var ids = new HashSet<Guid>();
        foreach (var experience in experiences)
        {
            Validate(experience);
            if (!ids.Add(experience.Id))
            {
                throw new InvalidDataException("Je verhalen konden niet worden geladen. De lijst bevat dubbele verhalen.");
            }
        }
        return experiences;
    }

    private async Task WriteAsync(List<ExperienceDefinition> experiences)
    {
        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".experiences-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                await JsonSerializer.SerializeAsync(stream, experiences, JsonOptions);
                await stream.FlushAsync();
            }
            File.Move(temporaryPath, _path, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static void Validate(ExperienceDefinition? experience)
    {
        if (experience is null || experience.Id == Guid.Empty
            || string.IsNullOrWhiteSpace(experience.Name)
            || string.IsNullOrWhiteSpace(experience.VideoId)
            || experience.EndingTitle is null || experience.EndingMessage is null
            || experience.CreatedAt == default || experience.LastModifiedAt == default
            || !Enum.IsDefined(experience.ThemeCategory)
            || !Enum.IsDefined(experience.ThemeVariant)
            || !Enum.IsDefined(experience.PlaybackOrientation))
        {
            throw new InvalidDataException("Je verhalen konden niet worden geladen. De lijst bevat een ongeldig verhaal.");
        }
    }
}
