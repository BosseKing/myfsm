import 'dart:io';

import 'package:dio/dio.dart';
import 'package:file_picker/file_picker.dart';
import 'package:image_picker/image_picker.dart';

import 'api/api_client.dart';
import 'api/api_error.dart';

/// Fichier choisi sur le téléphone, prêt à être envoyé.
class LocalFile {
  const LocalFile({required this.path, required this.name, required this.size});
  final String path, name;
  final int size;

  bool get isImage => const {'jpg', 'jpeg', 'png', 'webp', 'heic'}.contains(extension);
  String get extension => name.contains('.') ? name.split('.').last.toLowerCase() : '';
}

/// Même limite que le serveur (20 Mo par envoi).
const maxUploadBytes = 20 * 1024 * 1024;

final _images = ImagePicker();

/// Photos de la galerie, réduites comme sur le site (2000 px, JPEG 85 %) : envoi rapide, moins de 20 Mo.
Future<List<LocalFile>> pickPhotos({int limit = 10}) async {
  if (limit <= 0) return const [];
  final files = await _images.pickMultiImage(maxWidth: 2000, maxHeight: 2000, imageQuality: 85, limit: limit > 1 ? limit : null);
  return [for (final f in files.take(limit)) LocalFile(path: f.path, name: f.name, size: await f.length())];
}

/// Une photo prise avec l'appareil photo.
Future<LocalFile?> takePhoto() async {
  final f = await _images.pickImage(source: ImageSource.camera, maxWidth: 2000, maxHeight: 2000, imageQuality: 85);
  return f == null ? null : LocalFile(path: f.path, name: f.name, size: await f.length());
}

/// Un document (PDF, Word, PowerPoint) ou une image, depuis les fichiers du téléphone.
Future<LocalFile?> pickDocument() async {
  final result = await FilePicker.pickFiles(
    type: FileType.custom,
    allowedExtensions: const ['pdf', 'doc', 'docx', 'ppt', 'pptx', 'jpg', 'jpeg', 'png'],
  );
  final f = result.firstOrNull;
  if (f == null || f.path == null) return null;
  return LocalFile(path: f.path!, name: f.name, size: await File(f.path!).length());
}

DioMediaType _type(LocalFile f) => DioMediaType.parse(switch (f.extension) {
      'jpg' || 'jpeg' => 'image/jpeg',
      'png' => 'image/png',
      'webp' => 'image/webp',
      'heic' => 'image/heic',
      'pdf' => 'application/pdf',
      'doc' => 'application/msword',
      'docx' => 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
      'ppt' => 'application/vnd.ms-powerpoint',
      'pptx' => 'application/vnd.openxmlformats-officedocument.presentationml.presentation',
      _ => 'application/octet-stream',
    });

/// Envoi multipart (champ [field] pour chaque fichier, plus [fields]) avec la session de l'appli.
/// Erreurs converties en [ApiError] (messages du site) ; un envoi trop lourd est refusé avant de partir.
Future<Map<String, dynamic>> uploadFiles(
  Dio dio,
  String path,
  List<LocalFile> files, {
  String field = 'file',
  Map<String, String> fields = const {},
  void Function(double ratio)? onProgress,
}) async {
  final total = files.fold<int>(0, (sum, f) => sum + f.size);
  if (total > maxUploadBytes) {
    throw ApiError('Envoi trop lourd : 20 Mo au maximum. Envoyez moins de fichiers à la fois.', 413, 'file_too_large', const {});
  }
  final form = FormData.fromMap({
    ...fields,
    field: [for (final f in files) await MultipartFile.fromFile(f.path, filename: f.name, contentType: _type(f))],
  });
  final response = await guard(dio.post<Map<String, dynamic>>(
    path,
    data: form,
    // Le serveur vérifie les fichiers (et assemble les photos en PDF) : plus long qu'une requête simple.
    options: Options(sendTimeout: const Duration(minutes: 3), receiveTimeout: const Duration(minutes: 2)),
    onSendProgress: onProgress == null ? null : (sent, all) => all > 0 ? onProgress(sent / all) : null,
  ));
  return response.data ?? const {};
}
