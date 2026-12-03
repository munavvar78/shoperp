import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../storage/secure_storage_service.dart';

class AppSettingsState {
  final String localeCode; // 'en', 'hi', 'gu'
  final ThemeMode themeMode;
  final String receiptPaperWidth; // '58mm' or '80mm'

  const AppSettingsState({
    this.localeCode = 'en',
    this.themeMode = ThemeMode.light,
    this.receiptPaperWidth = '58mm',
  });

  Locale get locale => switch (localeCode) {
        'hi' => const Locale('hi', 'IN'),
        'gu' => const Locale('gu', 'IN'),
        _ => const Locale('en', 'IN'),
      };

  String get languageLabel => switch (localeCode) {
        'hi' => 'हिंदी (Hindi)',
        'gu' => 'ગુજરાતી (Gujarati)',
        _ => 'English (India)',
      };

  String get themeModeLabel => switch (themeMode) {
        ThemeMode.dark => 'Dark Mode',
        ThemeMode.system => 'System Default',
        ThemeMode.light => 'Light Mode',
      };

  AppSettingsState copyWith({
    String? localeCode,
    ThemeMode? themeMode,
    String? receiptPaperWidth,
  }) {
    return AppSettingsState(
      localeCode: localeCode ?? this.localeCode,
      themeMode: themeMode ?? this.themeMode,
      receiptPaperWidth: receiptPaperWidth ?? this.receiptPaperWidth,
    );
  }
}

class AppSettingsNotifier extends StateNotifier<AppSettingsState> {
  final SecureStorageService _storage;

  AppSettingsNotifier({SecureStorageService? storage})
      : _storage = storage ?? SecureStorageService(),
        super(const AppSettingsState()) {
    load();
  }

  Future<void> load() async {
    try {
      final localeCode = await _storage.getLocaleCode();
      final themeStr = await _storage.getThemeMode();
      final paperWidth = await _storage.getReceiptPaperWidth();
      state = AppSettingsState(
        localeCode: localeCode,
        themeMode: _parseTheme(themeStr),
        receiptPaperWidth: paperWidth,
      );
    } catch (_) {
      // Fall back safely to defaults on storage read errors (e.g. unit tests)
    }
  }

  Future<void> setLocaleCode(String code) async {
    final normalized = (code == 'hi' || code == 'gu') ? code : 'en';
    state = state.copyWith(localeCode: normalized);
    try {
      await _storage.setLocaleCode(normalized);
    } catch (_) {}
  }

  Future<void> setThemeMode(ThemeMode mode) async {
    state = state.copyWith(themeMode: mode);
    final str = switch (mode) {
      ThemeMode.dark => 'dark',
      ThemeMode.system => 'system',
      ThemeMode.light => 'light',
    };
    try {
      await _storage.setThemeMode(str);
    } catch (_) {}
  }

  Future<void> setReceiptPaperWidth(String width) async {
    final normalized = width == '80mm' ? '80mm' : '58mm';
    state = state.copyWith(receiptPaperWidth: normalized);
    try {
      await _storage.setReceiptPaperWidth(normalized);
    } catch (_) {}
  }

  static ThemeMode _parseTheme(String value) {
    return switch (value) {
      'dark' => ThemeMode.dark,
      'system' => ThemeMode.system,
      _ => ThemeMode.light,
    };
  }
}

final appSettingsProvider =
    StateNotifierProvider<AppSettingsNotifier, AppSettingsState>(
  (ref) => AppSettingsNotifier(),
);

