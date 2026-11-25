// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';

import 'clients/me_client.dart';
import 'clients/invitations_client.dart';
import 'clients/edu_page_client.dart';
import 'clients/timetable_client.dart';
import 'clients/resources_client.dart';
import 'clients/network_client.dart';
import 'clients/search_client.dart';
import 'clients/classroom_client.dart';
import 'clients/app_client.dart';
import 'clients/groups_client.dart';
import 'clients/auth_client.dart';
import 'clients/verification_client.dart';
import 'clients/delegate_client.dart';
import 'clients/admin_client.dart';
import 'clients/rooms_client.dart';
import 'clients/announcements_client.dart';
import 'clients/moderation_client.dart';
import 'clients/feed_client.dart';
import 'clients/communities_client.dart';
import 'clients/posts_client.dart';
import 'clients/profiles_client.dart';
import 'clients/connections_client.dart';
import 'clients/notifications_client.dart';
import 'clients/interactions_client.dart';

/// myFsm API `vv1`.
///
/// API de la plateforme de la Faculté des Sciences de Monastir. Le refresh token est transmis dans un cookie HttpOnly (envoyer les requêtes /api/auth/* avec credentials).
class FsmApi {
  FsmApi(
    Dio dio, {
    String? baseUrl,
  })  : _dio = dio,
        _baseUrl = baseUrl;

  final Dio _dio;
  final String? _baseUrl;

  static String get version => 'v1';

  MeClient? _me;
  InvitationsClient? _invitations;
  EduPageClient? _eduPage;
  TimetableClient? _timetable;
  ResourcesClient? _resources;
  NetworkClient? _network;
  SearchClient? _search;
  ClassroomClient? _classroom;
  AppClient? _app;
  GroupsClient? _groups;
  AuthClient? _auth;
  VerificationClient? _verification;
  DelegateClient? _delegate;
  AdminClient? _admin;
  RoomsClient? _rooms;
  AnnouncementsClient? _announcements;
  ModerationClient? _moderation;
  FeedClient? _feed;
  CommunitiesClient? _communities;
  PostsClient? _posts;
  ProfilesClient? _profiles;
  ConnectionsClient? _connections;
  NotificationsClient? _notifications;
  InteractionsClient? _interactions;

  MeClient get me => _me ??= MeClient(_dio, baseUrl: _baseUrl);

  InvitationsClient get invitations => _invitations ??= InvitationsClient(_dio, baseUrl: _baseUrl);

  EduPageClient get eduPage => _eduPage ??= EduPageClient(_dio, baseUrl: _baseUrl);

  TimetableClient get timetable => _timetable ??= TimetableClient(_dio, baseUrl: _baseUrl);

  ResourcesClient get resources => _resources ??= ResourcesClient(_dio, baseUrl: _baseUrl);

  NetworkClient get network => _network ??= NetworkClient(_dio, baseUrl: _baseUrl);

  SearchClient get search => _search ??= SearchClient(_dio, baseUrl: _baseUrl);

  ClassroomClient get classroom => _classroom ??= ClassroomClient(_dio, baseUrl: _baseUrl);

  AppClient get app => _app ??= AppClient(_dio, baseUrl: _baseUrl);

  GroupsClient get groups => _groups ??= GroupsClient(_dio, baseUrl: _baseUrl);

  AuthClient get auth => _auth ??= AuthClient(_dio, baseUrl: _baseUrl);

  VerificationClient get verification => _verification ??= VerificationClient(_dio, baseUrl: _baseUrl);

  DelegateClient get delegate => _delegate ??= DelegateClient(_dio, baseUrl: _baseUrl);

  AdminClient get admin => _admin ??= AdminClient(_dio, baseUrl: _baseUrl);

  RoomsClient get rooms => _rooms ??= RoomsClient(_dio, baseUrl: _baseUrl);

  AnnouncementsClient get announcements => _announcements ??= AnnouncementsClient(_dio, baseUrl: _baseUrl);

  ModerationClient get moderation => _moderation ??= ModerationClient(_dio, baseUrl: _baseUrl);

  FeedClient get feed => _feed ??= FeedClient(_dio, baseUrl: _baseUrl);

  CommunitiesClient get communities => _communities ??= CommunitiesClient(_dio, baseUrl: _baseUrl);

  PostsClient get posts => _posts ??= PostsClient(_dio, baseUrl: _baseUrl);

  ProfilesClient get profiles => _profiles ??= ProfilesClient(_dio, baseUrl: _baseUrl);

  ConnectionsClient get connections => _connections ??= ConnectionsClient(_dio, baseUrl: _baseUrl);

  NotificationsClient get notifications => _notifications ??= NotificationsClient(_dio, baseUrl: _baseUrl);

  InteractionsClient get interactions => _interactions ??= InteractionsClient(_dio, baseUrl: _baseUrl);
}
