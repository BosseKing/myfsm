// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'chapter_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ChapterDto _$ChapterDtoFromJson(Map<String, dynamic> json) => ChapterDto(
  id: json['id'] as String,
  title: json['title'] as String,
  position: (json['position'] as num).toInt(),
  materials: (json['materials'] as List<dynamic>)
      .map((e) => MaterialDto.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$ChapterDtoToJson(ChapterDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'position': instance.position,
      'materials': instance.materials,
    };
