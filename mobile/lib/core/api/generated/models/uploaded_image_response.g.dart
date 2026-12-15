// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'uploaded_image_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UploadedImageResponse _$UploadedImageResponseFromJson(
  Map<String, dynamic> json,
) => UploadedImageResponse(
  imageId: json['imageId'] as String,
  url: json['url'] as String,
  width: (json['width'] as num?)?.toInt(),
  height: (json['height'] as num?)?.toInt(),
);

Map<String, dynamic> _$UploadedImageResponseToJson(
  UploadedImageResponse instance,
) => <String, dynamic>{
  'imageId': instance.imageId,
  'url': instance.url,
  'width': instance.width,
  'height': instance.height,
};
