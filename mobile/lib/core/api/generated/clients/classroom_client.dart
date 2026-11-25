// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/admin_course_request.dart';
import '../models/assignment_detail.dart';
import '../models/assignment_request.dart';
import '../models/assignment_summary.dart';
import '../models/chapter_dto.dart';
import '../models/chapter_request.dart';
import '../models/classroom_me.dart';
import '../models/course_detail.dart';
import '../models/course_file_dto.dart';
import '../models/course_file_url.dart';
import '../models/course_list.dart';
import '../models/course_people.dart';
import '../models/course_post_dto.dart';
import '../models/course_post_request.dart';
import '../models/course_request.dart';
import '../models/create_group_request.dart';
import '../models/export_dto.dart';
import '../models/extension_request.dart';
import '../models/file_purpose.dart';
import '../models/grade_request.dart';
import '../models/group_members_request.dart';
import '../models/groups_view.dart';
import '../models/join_course_request.dart';
import '../models/join_course_result.dart';
import '../models/material_request.dart';
import '../models/my_submission.dart';
import '../models/order_request.dart';
import '../models/pilot_teacher_dto.dart';
import '../models/publish_grades_request.dart';
import '../models/publish_result.dart';
import '../models/reopen_request.dart';
import '../models/storage_report.dart';
import '../models/subject_option.dart';
import '../models/submission_table.dart';
import '../models/submission_view.dart';
import '../models/submit_request.dart';
import '../models/teacher_option.dart';
import '../models/user_id_request.dart';

part 'classroom_client.g.dart';

@RestApi()
abstract class ClassroomClient {
  factory ClassroomClient(Dio dio, {String? baseUrl}) = _ClassroomClient;

  /// Classroom activé ? Onglet « Cours » affiché (inscrit à un cours, enseignant pilote ou avec un cours) ?
  @GET('/api/classroom/me')
  Future<ClassroomMe> getClassroomMe();

  /// Espace de stockage par module et par cours, avec l'alerte à 80 % (tous modules, même Classroom désactivé).
  @GET('/api/admin/storage')
  Future<StorageReport> getStorageReport();

  /// Mes cours : actifs, archivés, anciens (mes rendus et mes notes seulement).
  @GET('/api/classroom/courses')
  Future<CourseList> listCourses();

  /// Enseignant pilote : créer un cours.
  @POST('/api/classroom/courses')
  Future<CourseDetail> createCourse({
    @Body() required CourseRequest body,
  });

  @GET('/api/classroom/courses/{id}')
  Future<CourseDetail> getCourse({
    @Path('id') required String id,
  });

  @PUT('/api/classroom/courses/{id}')
  Future<CourseDetail> updateCourse({
    @Path('id') required String id,
    @Body() required CourseRequest body,
  });

  /// Fin de semestre : lecture seule (propriétaire ou administration).
  @POST('/api/classroom/courses/{id}/archive')
  Future<CourseDetail> archiveCourse({
    @Path('id') required String id,
  });

  @POST('/api/classroom/courses/{id}/unarchive')
  Future<CourseDetail> unarchiveCourse({
    @Path('id') required String id,
  });

  @POST('/api/classroom/courses/{id}/code')
  Future<CourseDetail> regenerateCourseCode({
    @Path('id') required String id,
  });

  /// Matières de l'emploi du temps d'une filière et d'un niveau.
  @GET('/api/classroom/subjects')
  Future<List<SubjectOption>> getCourseSubjects({
    @Query('program') required String program,
    @Query('level') required int level,
  });

  /// Comptes enseignants (co-enseignants, pilote).
  @GET('/api/classroom/teacher-options')
  Future<List<TeacherOption>> searchCourseTeachers({
    @Query('q') String? q,
  });

  @POST('/api/classroom/courses/{id}/teachers')
  Future<CourseDetail> addCourseTeacher({
    @Path('id') required String id,
    @Body() required UserIdRequest body,
  });

  @DELETE('/api/classroom/courses/{id}/teachers/{userId}')
  Future<void> removeCourseTeacher({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @GET('/api/classroom/courses/{id}/people')
  Future<CoursePeople> getCoursePeople({
    @Path('id') required String id,
  });

  @POST('/api/classroom/courses/{id}/people/{userId}/remove')
  Future<CoursePeople> removeCourseStudent({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @POST('/api/classroom/courses/{id}/people/{userId}/restore')
  Future<CoursePeople> restoreCourseStudent({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @POST('/api/classroom/courses/{id}/requests/{userId}/accept')
  Future<CoursePeople> acceptCourseRequest({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @POST('/api/classroom/courses/{id}/requests/{userId}/refuse')
  Future<CoursePeople> refuseCourseRequest({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  /// Demande d'inscription avec le code d'accès (validée par un enseignant).
  @POST('/api/classroom/join')
  Future<JoinCourseResult> joinCourse({
    @Body() required JoinCourseRequest body,
  });

  /// À rendre, trié par date limite (days=7 : carte « À rendre bientôt »).
  @GET('/api/classroom/todo')
  Future<List<AssignmentSummary>> getCourseToDo({
    @Query('days') int? days,
  });

  /// Notes du cours en CSV (« ; », UTF-8 avec BOM, formules neutralisées).
  @GET('/api/classroom/courses/{id}/grades.csv')
  Future<void> exportCourseGrades({
    @Path('id') required String id,
  });

  @GET('/api/classroom/courses/{id}/posts')
  Future<List<CoursePostDto>> getCourseFeed({
    @Path('id') required String id,
  });

  @POST('/api/classroom/courses/{id}/posts')
  Future<CoursePostDto> createCoursePost({
    @Path('id') required String id,
    @Body() required CoursePostRequest body,
  });

  @PUT('/api/classroom/posts/{id}')
  Future<CoursePostDto> updateCoursePost({
    @Path('id') required String id,
    @Body() required CoursePostRequest body,
  });

  @DELETE('/api/classroom/posts/{id}')
  Future<void> deleteCoursePost({
    @Path('id') required String id,
  });

  @GET('/api/classroom/courses/{id}/chapters')
  Future<List<ChapterDto>> getCourseChapters({
    @Path('id') required String id,
  });

  @POST('/api/classroom/courses/{id}/chapters')
  Future<List<ChapterDto>> createCourseChapter({
    @Path('id') required String id,
    @Body() required ChapterRequest body,
  });

  @PUT('/api/classroom/courses/{id}/chapters/order')
  Future<List<ChapterDto>> reorderCourseChapters({
    @Path('id') required String id,
    @Body() required OrderRequest body,
  });

  @PUT('/api/classroom/chapters/{id}')
  Future<List<ChapterDto>> updateCourseChapter({
    @Path('id') required String id,
    @Body() required ChapterRequest body,
  });

  @DELETE('/api/classroom/chapters/{id}')
  Future<List<ChapterDto>> deleteCourseChapter({
    @Path('id') required String id,
  });

  @PUT('/api/classroom/chapters/{id}/order')
  Future<List<ChapterDto>> reorderCourseMaterials({
    @Path('id') required String id,
    @Body() required OrderRequest body,
  });

  @POST('/api/classroom/courses/{id}/materials')
  Future<List<ChapterDto>> createCourseMaterial({
    @Path('id') required String id,
    @Body() required MaterialRequest body,
  });

  @PUT('/api/classroom/materials/{id}')
  Future<List<ChapterDto>> updateCourseMaterial({
    @Path('id') required String id,
    @Body() required MaterialRequest body,
  });

  @DELETE('/api/classroom/materials/{id}')
  Future<List<ChapterDto>> deleteCourseMaterial({
    @Path('id') required String id,
  });

  /// Multipart, champ « files » ; purpose : Support, PieceJointe (enseignants) ou Rendu (étudiants inscrits). Rendus : PDF, JPG, PNG, DOCX, PPTX, ZIP (jamais ouvert), 25 Mo ; plusieurs photos sont assemblées en un PDF.
  @MultiPart()
  @POST('/api/classroom/courses/{id}/files')
  Future<CourseFileDto> uploadCourseFile({
    @Path('id') required String id,
    @Query('purpose') required FilePurpose purpose,
  });

  /// URL signée (5 min) : aperçu (PDF, images) ou téléchargement. Un rendu : ses auteurs et les enseignants seulement (404 sinon).
  @GET('/api/classroom/files/{id}/url')
  Future<CourseFileUrl> getCourseFileUrl({
    @Path('id') required String id,
    @Query('download') bool? download,
  });

  @GET('/api/classroom/courses/{id}/assignments')
  Future<List<AssignmentSummary>> listAssignments({
    @Path('id') required String id,
  });

  /// Date limite et verrouillage des groupes en heure de Tunis (« 2026-12-01T23:59:59 »).
  @POST('/api/classroom/courses/{id}/assignments')
  Future<AssignmentDetail> createAssignment({
    @Path('id') required String id,
    @Body() required AssignmentRequest body,
  });

  @GET('/api/classroom/assignments/{id}')
  Future<AssignmentDetail> getAssignment({
    @Path('id') required String id,
  });

  /// Date limite modifiée : statuts recalculés, rappel décalé.
  @PUT('/api/classroom/assignments/{id}')
  Future<AssignmentDetail> updateAssignment({
    @Path('id') required String id,
    @Body() required AssignmentRequest body,
  });

  /// 409 si le devoir a des rendus ou des notes.
  @DELETE('/api/classroom/assignments/{id}')
  Future<void> deleteAssignment({
    @Path('id') required String id,
  });

  /// Mon statut, mes versions (accusé de réception), ma note publiée.
  @GET('/api/classroom/assignments/{id}/my-submission')
  Future<MySubmission> getMySubmission({
    @Path('id') required String id,
  });

  /// Nouvelle version (10 fichiers, 50 Mo au plus), horodatée par le serveur.
  @POST('/api/classroom/assignments/{id}/my-submission')
  Future<MySubmission> submit({
    @Path('id') required String id,
    @Body() required SubmitRequest body,
  });

  /// Enseignants : tableau des rendus par étudiant ou par groupe.
  @GET('/api/classroom/assignments/{id}/submissions')
  Future<SubmissionTable> getSubmissionTable({
    @Path('id') required String id,
  });

  /// Enseignants : versions d'un rendu (404 pour un étudiant).
  @GET('/api/classroom/submissions/{id}')
  Future<SubmissionView> getSubmission({
    @Path('id') required String id,
  });

  /// Note en brouillon (une note publiée reste publiée et l'étudiant est prévenu).
  @PUT('/api/classroom/assignments/{id}/grades/{userId}')
  Future<SubmissionTable> setGrade({
    @Path('id') required String id,
    @Path('userId') required String userId,
    @Body() required GradeRequest body,
  });

  /// Note de groupe copiée pour chaque membre, puis ajustable.
  @PUT('/api/classroom/assignments/{id}/groups/{groupId}/grade')
  Future<SubmissionTable> setGroupGrade({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
    @Body() required GradeRequest body,
  });

  /// Publie les notes en brouillon (toutes, ou userIds).
  @POST('/api/classroom/assignments/{id}/grades/publish')
  Future<PublishResult> publishGrades({
    @Path('id') required String id,
    @Body() required PublishGradesRequest body,
  });

  /// Rouvrir un rendu noté (étudiant ou groupe) : la note repasse en brouillon, l'étudiant est prévenu.
  @POST('/api/classroom/assignments/{id}/reopen')
  Future<SubmissionTable> reopenSubmission({
    @Path('id') required String id,
    @Body() required ReopenRequest body,
  });

  @POST('/api/classroom/assignments/{id}/extensions')
  Future<SubmissionTable> grantExtension({
    @Path('id') required String id,
    @Body() required ExtensionRequest body,
  });

  @DELETE('/api/classroom/assignments/{id}/extensions/{extensionId}')
  Future<SubmissionTable> removeExtension({
    @Path('id') required String id,
    @Path('extensionId') required String extensionId,
  });

  @GET('/api/classroom/assignments/{id}/groups')
  Future<GroupsView> getAssignmentGroups({
    @Path('id') required String id,
  });

  @POST('/api/classroom/assignments/{id}/groups')
  Future<GroupsView> createAssignmentGroup({
    @Path('id') required String id,
    @Body() required CreateGroupRequest body,
  });

  @POST('/api/classroom/assignments/{id}/groups/{groupId}/invite')
  Future<GroupsView> inviteToAssignmentGroup({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
    @Body() required GroupMembersRequest body,
  });

  @POST('/api/classroom/assignments/{id}/groups/{groupId}/accept')
  Future<GroupsView> acceptAssignmentGroupInvitation({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
  });

  @POST('/api/classroom/assignments/{id}/groups/{groupId}/decline')
  Future<GroupsView> declineAssignmentGroupInvitation({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
  });

  @POST('/api/classroom/assignments/{id}/groups/{groupId}/leave')
  Future<GroupsView> leaveAssignmentGroup({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
  });

  @PUT('/api/classroom/assignments/{id}/groups/{groupId}/members')
  Future<GroupsView> setAssignmentGroupMembers({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
    @Body() required GroupMembersRequest body,
  });

  @DELETE('/api/classroom/assignments/{id}/groups/{groupId}')
  Future<GroupsView> deleteAssignmentGroup({
    @Path('id') required String id,
    @Path('groupId') required String groupId,
  });

  /// Archive ZIP de tous les rendus (préparée en arrière-plan, gardée 24 h).
  @POST('/api/classroom/assignments/{id}/export')
  Future<ExportDto> exportSubmissions({
    @Path('id') required String id,
  });

  @GET('/api/classroom/exports/{id}')
  Future<ExportDto> getSubmissionsExport({
    @Path('id') required String id,
  });

  /// Enseignants autorisés à créer des cours (phase pilote).
  @GET('/api/admin/classroom/pilots')
  Future<List<PilotTeacherDto>> getPilotTeachers();

  @PUT('/api/admin/classroom/pilots/{userId}')
  Future<List<PilotTeacherDto>> addPilotTeacher({
    @Path('userId') required String userId,
  });

  /// Retire l'autorisation de créer des cours (les cours existants restent).
  @DELETE('/api/admin/classroom/pilots/{userId}')
  Future<List<PilotTeacherDto>> removePilotTeacher({
    @Path('userId') required String userId,
  });

  /// Créer un cours pour un enseignant (il en devient le propriétaire).
  @POST('/api/admin/classroom/courses')
  Future<CourseDetail> adminCreateCourse({
    @Body() required AdminCourseRequest body,
  });
}
