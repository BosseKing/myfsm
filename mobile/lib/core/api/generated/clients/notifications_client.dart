// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/device_dto.dart';
import '../models/mute_dto.dart';
import '../models/mute_request.dart';
import '../models/notification_page.dart';
import '../models/open_result.dart';
import '../models/push_key.dart';
import '../models/settings_dto.dart';
import '../models/settings_request.dart';
import '../models/subscription_request.dart';
import '../models/unread_count.dart';
import '../models/unsubscribe_request.dart';

part 'notifications_client.g.dart';

@RestApi()
abstract class NotificationsClient {
  factory NotificationsClient(Dio dio, {String? baseUrl}) = _NotificationsClient;

  /// Notifications (20 par page) ; contenu devenu inaccessible : « Contenu indisponible ».
  @GET('/api/notifications')
  Future<NotificationPage> listNotifications({
    @Query('unread') bool? unread,
    @Query('cursor') DateTime? cursor,
  });

  @GET('/api/notifications/unread-count')
  Future<UnreadCount> unreadNotifications();

  /// Marque comme lue et renvoie le lien (ou « indisponible »).
  @POST('/api/notifications/{id}/open')
  Future<OpenResult> openNotification({
    @Path('id') required String id,
  });

  @POST('/api/notifications/read-all')
  Future<void> readAllNotifications();

  @DELETE('/api/notifications/{id}')
  Future<void> deleteNotification({
    @Path('id') required String id,
  });

  @GET('/api/notifications/settings')
  Future<SettingsDto> notificationSettings();

  /// Par catégorie : dans l'appli / push / désactivé (Compte et Modération : jamais désactivés) ; heures calmes.
  @PUT('/api/notifications/settings')
  Future<SettingsDto> saveNotificationSettings({
    @Body() required SettingsRequest body,
  });

  @GET('/api/notifications/mutes')
  Future<List<MuteDto>> listMutes();

  /// Couper les notifications d'un club, d'un groupe ou d'une publication (club:…, group:…, post:…, cpost:…).
  @PUT('/api/notifications/mutes/{key}')
  Future<void> mute({
    @Path('key') required String key,
    @Body() required MuteRequest body,
  });

  @DELETE('/api/notifications/mutes/{key}')
  Future<void> unmute({
    @Path('key') required String key,
  });

  /// Clé publique VAPID (null : push non configuré).
  @GET('/api/push/key')
  Future<PushKey> pushKey();

  @GET('/api/push/subscriptions')
  Future<List<DeviceDto>> listPushDevices({
    @Query('current') String? current,
  });

  @POST('/api/push/subscriptions')
  Future<void> subscribePush({
    @Body() required SubscriptionRequest body,
  });

  /// Désabonne cet appareil (adresse dans le corps).
  @POST('/api/push/subscriptions/remove')
  Future<void> unsubscribePush({
    @Body() required UnsubscribeRequest body,
  });

  @DELETE('/api/push/subscriptions/{id}')
  Future<void> removePushDevice({
    @Path('id') required String id,
  });
}
