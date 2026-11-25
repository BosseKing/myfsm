// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'publish_options.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PublishOptions _$PublishOptionsFromJson(Map<String, dynamic> json) =>
    PublishOptions(
      canPublish: json['canPublish'] as bool,
      anyTarget: json['anyTarget'] as bool,
      canTargetFac: json['canTargetFac'] as bool,
      suggested: (json['suggested'] as List<dynamic>)
          .map((e) => TargetDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      activePins: (json['activePins'] as num).toInt(),
      maxActivePins: (json['maxActivePins'] as num?)?.toInt(),
    );

Map<String, dynamic> _$PublishOptionsToJson(PublishOptions instance) =>
    <String, dynamic>{
      'canPublish': instance.canPublish,
      'anyTarget': instance.anyTarget,
      'canTargetFac': instance.canTargetFac,
      'suggested': instance.suggested,
      'activePins': instance.activePins,
      'maxActivePins': instance.maxActivePins,
    };
