using Lumikey.Core.Models;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Services;

/// <summary>Anlegen, Umbenennen, Duplizieren und Löschen von Profilen mit allen Regeln.</summary>
public sealed class ProfileService(LumikeyStore store)
{
    public const int MaxNameLength = 60;

    public IReadOnlyList<RgbProfile> Profiles => store.Profiles;

    public RgbProfile DefaultProfile =>
        store.Profiles.FirstOrDefault(p => p.Id == store.Settings.DefaultProfileId) ?? store.Profiles[0];

    public RgbProfile? Find(Guid id) => store.Profiles.FirstOrDefault(p => p.Id == id);

    /// <summary>Profil, das für eine Tastatur gilt (zugewiesen oder Standard).</summary>
    public RgbProfile ResolveFor(KeyboardEntry keyboard) =>
        keyboard.ProfileId is { } id && Find(id) is { } p ? p : DefaultProfile;

    public RgbProfile Create(string? name = null)
    {
        var profile = new RgbProfile { Name = UniqueName(string.IsNullOrWhiteSpace(name) ? "Neues Profil" : name.Trim()) };
        store.Profiles.Add(profile);
        return profile;
    }

    public RgbProfile Duplicate(RgbProfile source)
    {
        var copy = source.Clone();
        copy.Id = Guid.NewGuid();
        copy.Name = UniqueName($"{source.Name} (Kopie)");
        store.Profiles.Insert(store.Profiles.IndexOf(source) + 1, copy);
        return copy;
    }

    /// <summary>Prüft einen neuen Namen. Gibt eine Fehlermeldung zurück oder null, wenn er gültig ist.</summary>
    public string? ValidateName(string? name, RgbProfile? except = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Der Name darf nicht leer sein.";
        }

        if (name.Trim().Length > MaxNameLength)
        {
            return $"Der Name darf höchstens {MaxNameLength} Zeichen lang sein.";
        }

        return store.Profiles.Any(p => !ReferenceEquals(p, except) && string.Equals(p.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase))
            ? "Ein Profil mit diesem Namen gibt es bereits."
            : null;
    }

    public void Rename(RgbProfile profile, string newName)
    {
        var error = ValidateName(newName, profile);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(newName));
        }

        profile.Name = newName.Trim();
    }

    /// <summary>
    /// Löscht ein Profil. Das letzte Profil kann nicht gelöscht werden. Tastaturen, die das Profil
    /// nutzen, fallen auf das Standardprofil zurück; war es das Standardprofil, wird das erste übrige Profil Standard.
    /// </summary>
    public bool Delete(RgbProfile profile)
    {
        if (store.Profiles.Count <= 1 || !store.Profiles.Remove(profile))
        {
            return false;
        }

        if (store.Settings.DefaultProfileId == profile.Id)
        {
            store.Settings.DefaultProfileId = store.Profiles[0].Id;
        }

        foreach (var keyboard in store.Keyboards.Where(k => k.ProfileId == profile.Id))
        {
            keyboard.ProfileId = null;
        }

        return true;
    }

    public void SetDefault(RgbProfile profile) => store.Settings.DefaultProfileId = profile.Id;

    public string UniqueName(string baseName)
    {
        if (baseName.Length > MaxNameLength)
        {
            baseName = baseName[..MaxNameLength].TrimEnd();
        }

        if (ValidateName(baseName) is null)
        {
            return baseName;
        }

        for (var i = 2; ; i++)
        {
            var candidate = $"{baseName} {i}";
            if (ValidateName(candidate) is null)
            {
                return candidate;
            }
        }
    }
}
