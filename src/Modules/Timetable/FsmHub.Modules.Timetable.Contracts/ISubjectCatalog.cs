using System.Globalization;
using System.Text;

namespace FsmHub.Modules.Timetable.Contracts;

/// <summary>Matière de l'emploi du temps. Key : forme normalisée stable (« algebre1 ») ; Name : nom affiché (« Algèbre1 »).</summary>
public sealed record SubjectInfo(string Key, string Name);

/// <summary>Matières enseignées à une filière et un niveau, d'après l'emploi du temps EduPage en vigueur.</summary>
public interface ISubjectCatalog
{
    /// <summary>Liste vide si aucun emploi du temps n'est importé ou si la filière / le niveau n'a pas de cours.</summary>
    Task<IReadOnlyList<SubjectInfo>> GetSubjectsAsync(string program, int level, CancellationToken cancellationToken = default);
}

public static class SubjectKeys
{
    /// <summary>
    /// Clé d'une matière : sans accents, minuscules, lettres et chiffres seulement.
    /// « Algèbre 1 », « algebre1 » et « ALGÈBRE-1 » donnent la même clé « algebre1 ».
    /// </summary>
    public static string Normalize(string name)
    {
        var decomposed = name.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        var key = builder.ToString();
        return key.Length > 120 ? key[..120] : key;
    }
}
