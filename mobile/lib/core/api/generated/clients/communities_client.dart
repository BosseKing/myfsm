// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/club_category.dart';
import '../models/community_detail.dart';
import '../models/community_kind.dart';
import '../models/community_log_dto.dart';
import '../models/community_moderation_request.dart';
import '../models/community_page.dart';
import '../models/community_request.dart';
import '../models/community_status.dart';
import '../models/community_summary.dart';
import '../models/decision_request.dart';
import '../models/invitation_dto.dart';
import '../models/invite_request.dart';
import '../models/invite_result.dart';
import '../models/membership.dart';
import '../models/membership_request.dart';
import '../models/my_club_dto.dart';
import '../models/owner_request.dart';
import '../models/person_dto.dart';
import '../models/post_dto.dart';
import '../models/post_page.dart';
import '../models/post_request.dart';
import '../models/report_target.dart';
import '../models/reported_item.dart';
import '../models/role_request.dart';
import '../models/transfer_request.dart';
import '../models/uploaded_image_response.dart';
import '../models/user_search_result.dart';

part 'communities_client.g.dart';

@RestApi()
abstract class CommunitiesClient {
  factory CommunitiesClient(Dio dio, {String? baseUrl}) = _CommunitiesClient;

  /// Annuaire des clubs validés : recherche (nom, description) et catégorie.
  @GET('/api/communities/clubs')
  Future<CommunityPage> listClubs({
    @Query('q') String? q,
    @Query('category') ClubCategory? category,
    @Query('page') int? page,
  });

  /// Demande de création de club (validée ou refusée par l'administration). 409 name_taken.
  @POST('/api/communities/clubs')
  Future<CommunityDetail> requestClub({
    @Body() required CommunityRequest body,
  });

  /// Clubs suivis, dont je suis membre ou dans l'équipe, et mes demandes en attente.
  @GET('/api/communities/clubs/mine')
  Future<List<CommunitySummary>> myClubs();

  @GET('/api/communities/clubs/requests')
  Future<List<CommunityDetail>> myClubRequests();

  @GET('/api/communities/clubs/by-slug/{slug}')
  Future<CommunityDetail> getClubBySlug({
    @Path('slug') required String slug,
  });

  /// Groupes visibles (les groupes secrets n'apparaissent jamais).
  @GET('/api/communities/groups')
  Future<List<CommunitySummary>> searchGroups({
    @Query('q') String? q,
  });

  /// Créer un groupe (10 au plus par compte). 409 group_limit.
  @POST('/api/communities/groups')
  Future<CommunityDetail> createGroup({
    @Body() required CommunityRequest body,
  });

  @GET('/api/communities/groups/mine')
  Future<List<CommunitySummary>> myGroups();

  @GET('/api/communities/groups/by-slug/{slug}')
  Future<CommunityDetail> getGroupBySlug({
    @Path('slug') required String slug,
  });

  @GET('/api/communities/invitations')
  Future<List<InvitationDto>> myGroupInvitations();

  /// Logo d'un club ou image d'un groupe (JPG, PNG ≤ 20 Mo, champ « file »).
  @MultiPart()
  @POST('/api/communities/images')
  Future<UploadedImageResponse> uploadCommunityLogo();

  @GET('/api/communities/{id}')
  Future<CommunityDetail> getCommunity({
    @Path('id') required String id,
  });

  @PUT('/api/communities/{id}')
  Future<CommunityDetail> updateCommunity({
    @Path('id') required String id,
    @Body() required CommunityRequest body,
  });

  /// Suppression logique (responsable / créateur) ; fichiers effacés ensuite.
  @DELETE('/api/communities/{id}')
  Future<void> deleteCommunity({
    @Path('id') required String id,
  });

  @PUT('/api/communities/{id}/follow')
  Future<CommunityDetail> followClub({
    @Path('id') required String id,
  });

  @DELETE('/api/communities/{id}/follow')
  Future<CommunityDetail> unfollowClub({
    @Path('id') required String id,
  });

  /// Trace des actions (administrateurs de la communauté, administration).
  @GET('/api/communities/{id}/history')
  Future<List<CommunityLogDto>> getCommunityHistory({
    @Path('id') required String id,
  });

  /// Club : « Je suis membre » (poste facultatif), à confirmer par un administrateur.
  @POST('/api/communities/{id}/membership')
  Future<CommunityDetail> declareClubMembership({
    @Path('id') required String id,
    @Body() required MembershipRequest body,
  });

  @DELETE('/api/communities/{id}/membership')
  Future<void> cancelMembershipRequest({
    @Path('id') required String id,
  });

  /// Groupe visible : demander à rejoindre (409 rejoin_blocked pendant 30 jours après un retrait).
  @POST('/api/communities/{id}/join')
  Future<CommunityDetail> requestToJoinGroup({
    @Path('id') required String id,
  });

  /// Inviter (administrateurs du groupe), 50 invitations par jour. Idempotent.
  @POST('/api/communities/{id}/invitations')
  Future<List<InviteResult>> inviteToGroup({
    @Path('id') required String id,
    @Body() required InviteRequest body,
  });

  @POST('/api/communities/{id}/invitation/accept')
  Future<CommunityDetail> acceptGroupInvitation({
    @Path('id') required String id,
  });

  @POST('/api/communities/{id}/invitation/decline')
  Future<CommunityDetail> declineGroupInvitation({
    @Path('id') required String id,
  });

  /// Ignorer définitivement les invitations de ce groupe.
  @POST('/api/communities/{id}/invitation/ignore')
  Future<void> ignoreGroupInvitations({
    @Path('id') required String id,
  });

  /// Membres confirmés ; demandes / déclarations / invitations pour les administrateurs.
  @GET('/api/communities/{id}/people')
  Future<List<PersonDto>> listCommunityPeople({
    @Path('id') required String id,
    @Query('status') Membership? status,
  });

  @POST('/api/communities/{id}/people/{userId}/confirm')
  Future<void> confirmMember({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @POST('/api/communities/{id}/people/{userId}/refuse')
  Future<void> refuseMember({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @POST('/api/communities/{id}/people/{userId}/remove')
  Future<void> removeMember({
    @Path('id') required String id,
    @Path('userId') required String userId,
  });

  @PUT('/api/communities/{id}/people/{userId}/role')
  Future<void> setMemberRole({
    @Path('id') required String id,
    @Path('userId') required String userId,
    @Body() required RoleRequest body,
  });

  /// Passation du rôle de responsable / créateur à un membre confirmé.
  @POST('/api/communities/{id}/transfer')
  Future<void> transferOwnership({
    @Path('id') required String id,
    @Body() required TransferRequest body,
  });

  /// Quitter. 409 must_transfer pour le responsable et le dernier administrateur.
  @POST('/api/communities/{id}/leave')
  Future<void> leaveCommunity({
    @Path('id') required String id,
  });

  @GET('/api/communities/{id}/posts')
  Future<PostPage> listCommunityPosts({
    @Path('id') required String id,
    @Query('cursor') DateTime? cursor,
  });

  /// Publier : texte, 10 images, lien YouTube / Facebook, vidéo envoyée (clubs), événement (clubs).
  @POST('/api/communities/{id}/posts')
  Future<PostDto> createPost({
    @Path('id') required String id,
    @Body() required PostRequest body,
  });

  /// Groupe : publications signalées (commentaires : file du moteur d'interactions, scope = communauté).
  @GET('/api/communities/{id}/moderation')
  Future<List<ReportedItem>> getCommunityModerationQueue({
    @Path('id') required String id,
  });

  /// Groupe : transmettre une publication ou un commentaire signalé à l'administration (automatique après 72 h).
  @POST('/api/community-moderation/{type}/{targetId}/escalate')
  Future<void> escalateReport({
    @Path('type') required ReportTarget type,
    @Path('targetId') required String targetId,
  });

  @POST('/api/community-moderation/{type}/{targetId}/remove')
  Future<void> removeCommunityContent({
    @Path('type') required ReportTarget type,
    @Path('targetId') required String targetId,
    @Body() required CommunityModerationRequest body,
  });

  @POST('/api/community-moderation/{type}/{targetId}/restore')
  Future<void> restoreCommunityContent({
    @Path('type') required ReportTarget type,
    @Path('targetId') required String targetId,
    @Body() required CommunityModerationRequest body,
  });

  /// Administration : publications de club signalées, publications de groupe transmises.
  @GET('/api/moderation/communities')
  Future<List<ReportedItem>> getPlatformCommunityQueue();

  /// Comptes vérifiés (3 caractères minimum, 10 résultats, 30 recherches par heure). Jamais d'e-mail.
  @GET('/api/users/search')
  Future<List<UserSearchResult>> searchUsers({
    @Query('q') String? q,
  });

  /// Participations confirmées à des clubs (profil).
  @GET('/api/me/clubs')
  Future<List<MyClubDto>> myConfirmedClubs();

  @GET('/api/admin/communities')
  Future<List<CommunityDetail>> adminListCommunities({
    @Query('status') CommunityStatus? status,
    @Query('kind') CommunityKind? kind,
    @Query('q') String? q,
  });

  @POST('/api/admin/communities/{id}/approve')
  Future<CommunityDetail> adminApproveClub({
    @Path('id') required String id,
  });

  @POST('/api/admin/communities/{id}/reject')
  Future<CommunityDetail> adminRejectClub({
    @Path('id') required String id,
    @Body() required DecisionRequest body,
  });

  @POST('/api/admin/communities/{id}/suspend')
  Future<CommunityDetail> adminSuspendCommunity({
    @Path('id') required String id,
    @Body() required DecisionRequest body,
  });

  @POST('/api/admin/communities/{id}/restore')
  Future<CommunityDetail> adminRestoreCommunity({
    @Path('id') required String id,
    @Body() required DecisionRequest body,
  });

  /// Réattribuer le rôle de responsable à un membre confirmé (responsable parti ou inactif), avec trace.
  @POST('/api/admin/communities/{id}/owner')
  Future<CommunityDetail> adminReassignOwner({
    @Path('id') required String id,
    @Body() required OwnerRequest body,
  });
}
