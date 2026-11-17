namespace FsmHub.Modules.Groups.Domain;

/// <summary>Type de diplôme, pour regrouper les filières dans les listes.</summary>
public enum ProgramCategory
{
    CyclePreparatoire,
    Licence,
    MastereProfessionnel,
    MastereRecherche,
    Autre,
}

/// <summary>
/// Noms complets des filières de la FSM (codes EduPage relevés en novembre 2026), pour que l'étudiant
/// reconnaisse sa filière au lieu de deviner une abréviation. Un code inconnu (nouvelle filière) reste
/// sélectionnable : son nom retombe sur le code et la catégorie est déduite du préfixe.
/// </summary>
public static class ProgramCatalog
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        // Cycle préparatoire
        ["MP"] = "Cycle préparatoire Mathématiques-Physique",
        ["PC"] = "Cycle préparatoire Physique-Chimie",

        // Licences
        ["LBDAD"] = "Licence Big Data et Analyse des Données",
        ["LC"] = "Licence Chimie",
        ["LCEE"] = "Licence Chimie de l'Eau et de l'Environnement",
        ["LCM"] = "Licence Chimie des Matériaux",
        ["LCMSN"] = "Licence Chimie Médicinale et Substances Naturelles",
        ["LCR"] = "Licence Chimie de Recherche",
        ["LEEA"] = "Licence Électronique, Électrotechnique et Automatique",
        ["LEI"] = "Licence Électronique Industrielle",
        ["LGLSI"] = "Licence Génie Logiciel et Systèmes d'Information",
        ["LIM"] = "Licence Instrumentation et Mesures",
        ["LM"] = "Licence Mathématiques",
        ["LMA"] = "Licence Mathématiques Appliquées",
        ["LP"] = "Licence Physique",
        ["LPC"] = "Licence Physique-Chimie",
        ["LPE"] = "Licence Physique Énergie",
        ["LSE"] = "Licence Systèmes Embarqués",
        ["LSI"] = "Licence Sciences de l'Informatique",

        // Mastères professionnels
        ["MPAPCE"] = "Mastère professionnel Analyses Physico-Chimiques et Environnement",
        ["MPIER"] = "Mastère professionnel Instrumentation pour l'Énergie Renouvelable",
        ["MPISE"] = "Mastère professionnel Instrumentation des Systèmes Embarqués",
        ["MPISI"] = "Mastère professionnel Ingénierie des Systèmes d'Information",
        ["MPITC"] = "Mastère professionnel Instrumentation et Télécommunications",
        ["MPSD"] = "Mastère professionnel Science des Données",

        // Mastères de recherche
        ["MRMA"] = "Mastère de recherche Mathématiques Appliquées",
        ["MRMNE"] = "Mastère de recherche Micro et Nanoélectronique",
        ["MRMNS"] = "Mastère de recherche Matériaux Nanostructurés",
        ["MRSPCM"] = "Mastère de recherche Synthèse et Physico-Chimie des Matériaux",
        ["MRSRAIA"] = "Mastère de recherche Systèmes de Raisonnement Automatique et Intelligence Artificielle",
        ["MRSRCO"] = "Mastère de recherche Synthèse et Réactivité en Chimie Organique",
    };

    public static string NameOf(string program) => Names.GetValueOrDefault(program, program);

    public static ProgramCategory CategoryOf(string program) => program.ToUpperInvariant() switch
    {
        "MP" or "PC" => ProgramCategory.CyclePreparatoire,
        var p when p.StartsWith("MP", StringComparison.Ordinal) => ProgramCategory.MastereProfessionnel,
        var p when p.StartsWith("MR", StringComparison.Ordinal) => ProgramCategory.MastereRecherche,
        var p when p.StartsWith('L') => ProgramCategory.Licence,
        _ => ProgramCategory.Autre,
    };
}
