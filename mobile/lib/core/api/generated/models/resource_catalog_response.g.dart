// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_catalog_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceCatalogResponse _$ResourceCatalogResponseFromJson(
  Map<String, dynamic> json,
) => ResourceCatalogResponse(
  program: json['program'] as String,
  level: (json['level'] as num).toInt(),
  canDeposit: json['canDeposit'] as bool,
  subjects: (json['subjects'] as List<dynamic>)
      .map((e) => SubjectSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$ResourceCatalogResponseToJson(
  ResourceCatalogResponse instance,
) => <String, dynamic>{
  'program': instance.program,
  'level': instance.level,
  'canDeposit': instance.canDeposit,
  'subjects': instance.subjects,
};
