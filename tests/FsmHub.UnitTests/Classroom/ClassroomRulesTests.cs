using System.Text;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;

namespace FsmHub.UnitTests.Classroom;

public sealed class ClassroomRulesTests
{
    // Date limite : 01/12/2026 à 23:59:59, heure de Tunis.
    private static readonly DateTimeOffset Due = ClassroomRules.ParseTunis("2026-12-01T23:59:59")!.Value;

    [Fact]
    public void A_deadline_typed_in_Tunis_time_is_stored_in_UTC()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 22, 59, 59, TimeSpan.Zero), Due);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 22, 59, 0, TimeSpan.Zero), ClassroomRules.ParseTunis("2026-12-01T23:59"));
        Assert.Null(ClassroomRules.ParseTunis("01/12/2026"));
        Assert.Equal("01/12/2026 à 23:59", ClassroomRules.FormatTunis(Due));
    }

    [Fact]
    public void Submitted_at_23_59_59_is_on_time_and_at_midnight_is_late()
    {
        Assert.True(ClassroomRules.OnTime(Due, Due));
        Assert.True(ClassroomRules.OnTime(Due.AddMilliseconds(999), Due)); // 23:59:59,999
        Assert.False(ClassroomRules.OnTime(Due.AddSeconds(1), Due)); // 00:00:00
        Assert.False(ClassroomRules.CanSubmit(Due.AddSeconds(1), Due, LatePolicy.Refuses));
        Assert.True(ClassroomRules.CanSubmit(Due.AddSeconds(1), Due, LatePolicy.AcceptesEnRetard));
    }

    [Fact]
    public void Statuses_are_computed_from_the_applicable_deadline()
    {
        var before = Due.AddHours(-1);
        var after = Due.AddSeconds(1);
        Assert.Equal(SubmissionStatus.ARendre, ClassroomRules.StatusOf(before, Due, null, false));
        Assert.Equal(SubmissionStatus.NonRendu, ClassroomRules.StatusOf(after, Due, null, false));
        Assert.Equal(SubmissionStatus.Rendu, ClassroomRules.StatusOf(after, Due, Due.AddMilliseconds(500), false));
        Assert.Equal(SubmissionStatus.RenduEnRetard, ClassroomRules.StatusOf(after, Due, after, false));
        Assert.Equal(SubmissionStatus.Note, ClassroomRules.StatusOf(after, Due, after, true));
        // Date limite avancée après le rendu : le même rendu devient en retard (rien n'est stocké).
        Assert.Equal(SubmissionStatus.RenduEnRetard, ClassroomRules.StatusOf(after, Due.AddDays(-2), Due.AddDays(-1), false));
    }

    [Fact]
    public void The_academic_year_starts_in_September()
    {
        Assert.Equal("2026-2027", ClassroomRules.AcademicYearOf(new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero)));
        Assert.Equal("2025-2026", ClassroomRules.AcademicYearOf(new DateTimeOffset(2026, 8, 31, 8, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Access_codes_have_no_ambiguous_characters()
    {
        for (var i = 0; i < 200; i++)
        {
            var code = ClassroomRules.NewAccessCode();
            Assert.Equal(7, code.Length);
            Assert.DoesNotContain(code, c => c is 'O' or '0' or 'I' or '1' or 'L');
        }
    }

    [Theory]
    [InlineData("=SOMME(A1:A9)", "'=SOMME(A1:A9)")]
    [InlineData("+33 6 00", "'+33 6 00")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("\tx", "'\tx")]
    [InlineData("Benali Yasmine", "Benali Yasmine")]
    [InlineData("12,5", "12,5")]
    [InlineData("Dupont; Jean", "\"Dupont; Jean\"")]
    [InlineData("Il a dit \"oui\"", "\"Il a dit \"\"oui\"\"\"")]
    public void Csv_cells_that_would_be_formulas_are_neutralised(string value, string expected) =>
        Assert.Equal(expected, Csv.Cell(value));

    [Fact]
    public void The_csv_starts_with_a_UTF8_BOM_and_keeps_accents()
    {
        var bytes = Csv.Build([["Étudiant", "Note"], ["Hédi Ben Salah", "15,5"], ["=1+1", "@x"]]);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal("Étudiant;Note\r\nHédi Ben Salah;15,5\r\n'=1+1;'@x\r\n", Encoding.UTF8.GetString(bytes[3..]));
    }

    [Fact]
    public void A_zip_is_accepted_for_submissions_only_and_never_opened()
    {
        // Signature ZIP suivie d'octets quelconques : jamais décompressé, donc jamais rejeté pour son contenu.
        byte[] zip = [0x50, 0x4B, 0x03, 0x04, 0xDE, 0xAD, 0xBE, 0xEF, 0x00];
        Assert.Equal(FileKind.Zip, FileSniffer.DetectSubmission(zip, "projet.zip"));
        Assert.Null(FileSniffer.Detect(zip)); // ressources, supports : refusé
        Assert.Null(FileSniffer.DetectSubmission(zip, "projet.docx")); // faux DOCX
        Assert.Null(FileSniffer.DetectSubmission("MZ\u0090\0"u8.ToArray(), "virus.zip")); // exécutable renommé
        Assert.Equal(FileKind.Pdf, FileSniffer.DetectSubmission("%PDF-1.7"u8.ToArray(), "rapport.pdf"));
        Assert.Equal("application/zip", FileSniffer.ContentType(FileKind.Zip));
    }

    [Fact]
    public void Course_notifications_have_their_own_categories_and_the_reminder_waits_for_the_end_of_quiet_hours()
    {
        Assert.Equal(NotificationCategory.CoursDevoirs, NotificationRules.CategoryOf(NotificationKind.AssignmentNew, false));
        Assert.Equal(NotificationCategory.CoursDevoirs, NotificationRules.CategoryOf(NotificationKind.GradePublished, false));
        Assert.Equal(NotificationCategory.CoursDevoirs, NotificationRules.CategoryOf(NotificationKind.SubmissionComment, false));
        Assert.Equal(NotificationCategory.CoursDevoirs, NotificationRules.CategoryOf(NotificationKind.ExtensionGranted, false));
        Assert.Equal(NotificationCategory.CoursContenu, NotificationRules.CategoryOf(NotificationKind.CourseMaterial, false));
        Assert.Equal(NotificationCategory.CoursContenu, NotificationRules.CategoryOf(NotificationKind.CoursePost, false));
        Assert.Equal(NotificationCategory.Rappels, NotificationRules.CategoryOf(NotificationKind.AssignmentReminder, false));
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.CoursDevoirs));
        Assert.Equal(DeliveryMode.Appli, NotificationRules.DefaultMode(NotificationCategory.CoursContenu));
        Assert.True(NotificationRules.DeferredAfterQuietHours(NotificationKind.AssignmentReminder, false));
        Assert.False(NotificationRules.DeferredAfterQuietHours(NotificationKind.AssignmentNew, false));
        Assert.False(NotificationRules.DeferredAfterQuietHours(NotificationKind.EventReminder, false));
    }
}
