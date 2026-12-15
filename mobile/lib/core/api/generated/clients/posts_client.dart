// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/post_dto.dart';
import '../models/post_request.dart';
import '../models/uploaded_image_response.dart';
import '../models/uploaded_video_response.dart';

part 'posts_client.g.dart';

@RestApi()
abstract class PostsClient {
  factory PostsClient(Dio dio, {String? baseUrl}) = _PostsClient;

  /// Image d'une publication (multipart : communityId + file). JPG, PNG ≤ 20 Mo, sans EXIF.
  @MultiPart()
  @POST('/api/posts/images')
  Future<UploadedImageResponse> uploadPostImage();

  /// Vidéo (clubs validés) : 2 min et 200 Mo au plus, recompressée en arrière-plan (multipart : communityId + file).
  @MultiPart()
  @POST('/api/posts/videos')
  Future<UploadedVideoResponse> uploadPostVideo();

  @GET('/api/posts/{id}')
  Future<PostDto> getPost({
    @Path('id') required String id,
  });

  @PUT('/api/posts/{id}')
  Future<PostDto> updatePost({
    @Path('id') required String id,
    @Body() required PostRequest body,
  });

  @DELETE('/api/posts/{id}')
  Future<void> deletePost({
    @Path('id') required String id,
  });

  /// « Ça m'intéresse » sur un événement (idempotent).
  @PUT('/api/posts/{id}/interest')
  Future<PostDto> markInterested({
    @Path('id') required String id,
  });

  @DELETE('/api/posts/{id}/interest')
  Future<PostDto> unmarkInterested({
    @Path('id') required String id,
  });
}
