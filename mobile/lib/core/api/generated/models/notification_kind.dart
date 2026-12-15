// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

@JsonEnum()
enum NotificationKind {
  @JsonValue('ConnectionRequest')
  connectionRequest('ConnectionRequest'),
  @JsonValue('ConnectionAccepted')
  connectionAccepted('ConnectionAccepted'),
  @JsonValue('PostLiked')
  postLiked('PostLiked'),
  @JsonValue('PostCommented')
  postCommented('PostCommented'),
  @JsonValue('CommentReplied')
  commentReplied('CommentReplied'),
  @JsonValue('MembershipConfirmed')
  membershipConfirmed('MembershipConfirmed'),
  @JsonValue('MembershipRefused')
  membershipRefused('MembershipRefused'),
  @JsonValue('CommunityRoleChanged')
  communityRoleChanged('CommunityRoleChanged'),
  @JsonValue('ClubRequestApproved')
  clubRequestApproved('ClubRequestApproved'),
  @JsonValue('ClubRequestRefused')
  clubRequestRefused('ClubRequestRefused'),
  @JsonValue('ClubPost')
  clubPost('ClubPost'),
  @JsonValue('ClubEvent')
  clubEvent('ClubEvent'),
  @JsonValue('EventReminder')
  eventReminder('EventReminder'),
  @JsonValue('GroupInvitation')
  groupInvitation('GroupInvitation'),
  @JsonValue('GroupRequestAccepted')
  groupRequestAccepted('GroupRequestAccepted'),
  @JsonValue('GroupJoinRequest')
  groupJoinRequest('GroupJoinRequest'),
  @JsonValue('GroupPost')
  groupPost('GroupPost'),
  @JsonValue('CommunityPostCommented')
  communityPostCommented('CommunityPostCommented'),
  @JsonValue('CommunityCommentReplied')
  communityCommentReplied('CommunityCommentReplied'),
  @JsonValue('Announcement')
  announcement('Announcement'),
  @JsonValue('AnnouncementCommented')
  announcementCommented('AnnouncementCommented'),
  @JsonValue('AnnouncementCommentReplied')
  announcementCommentReplied('AnnouncementCommentReplied'),
  @JsonValue('ContentHidden')
  contentHidden('ContentHidden'),
  @JsonValue('ContentRemoved')
  contentRemoved('ContentRemoved'),
  @JsonValue('PostingSuspended')
  postingSuspended('PostingSuspended'),
  @JsonValue('ModerationQueue')
  moderationQueue('ModerationQueue'),
  @JsonValue('StorageAlert')
  storageAlert('StorageAlert'),
  @JsonValue('AccountVerified')
  accountVerified('AccountVerified'),
  @JsonValue('RoleChanged')
  roleChanged('RoleChanged'),
  @JsonValue('MustReselectGroup')
  mustReselectGroup('MustReselectGroup'),
  @JsonValue('AssignmentNew')
  assignmentNew('AssignmentNew'),
  @JsonValue('AssignmentReminder')
  assignmentReminder('AssignmentReminder'),
  @JsonValue('GradePublished')
  gradePublished('GradePublished'),
  @JsonValue('SubmissionComment')
  submissionComment('SubmissionComment'),
  @JsonValue('SubmissionReopened')
  submissionReopened('SubmissionReopened'),
  @JsonValue('ExtensionGranted')
  extensionGranted('ExtensionGranted'),
  @JsonValue('CourseMaterial')
  courseMaterial('CourseMaterial'),
  @JsonValue('CoursePost')
  coursePost('CoursePost'),
  @JsonValue('CoursePostCommented')
  coursePostCommented('CoursePostCommented'),
  @JsonValue('CourseJoinRequest')
  courseJoinRequest('CourseJoinRequest'),
  @JsonValue('CourseGroupsLocked')
  courseGroupsLocked('CourseGroupsLocked'),
  @JsonValue('CourseAdded')
  courseAdded('CourseAdded'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const NotificationKind(this.json);

  factory NotificationKind.fromJson(dynamic json) => values.firstWhere(
        (e) => e.json == json,
        orElse: () => $unknown,
      );

  final dynamic json;
  dynamic toJson() {
    final value = json;
    if (value == null) {
      throw StateError('Cannot convert enum value with null JSON representation to dynamic. '
          'This usually happens for \$unknown or @JsonValue(null) entries.');
    }
    return value as dynamic;
  }

  @override
  String toString() => json?.toString() ?? super.toString();
  /// Returns all defined enum values excluding the $unknown value.
  static List<NotificationKind> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
