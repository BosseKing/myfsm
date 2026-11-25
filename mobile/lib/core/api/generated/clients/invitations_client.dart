// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/accept_invitation_request.dart';

part 'invitations_client.g.dart';

@RestApi()
abstract class InvitationsClient {
  factory InvitationsClient(Dio dio, {String? baseUrl}) = _InvitationsClient;

  /// Active un compte Enseignant / Admin en choisissant son mot de passe.
  @POST('/api/invitations/accept')
  Future<void> acceptInvitation({
    @Body() required AcceptInvitationRequest body,
  });
}
