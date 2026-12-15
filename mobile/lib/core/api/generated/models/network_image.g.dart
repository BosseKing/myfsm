// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_image.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkImage _$NetworkImageFromJson(Map<String, dynamic> json) => NetworkImage(
  id: json['id'] as String,
  url: json['url'] as String,
  largeUrl: json['largeUrl'] as String,
  width: (json['width'] as num).toInt(),
  height: (json['height'] as num).toInt(),
);

Map<String, dynamic> _$NetworkImageToJson(NetworkImage instance) =>
    <String, dynamic>{
      'id': instance.id,
      'url': instance.url,
      'largeUrl': instance.largeUrl,
      'width': instance.width,
      'height': instance.height,
    };
