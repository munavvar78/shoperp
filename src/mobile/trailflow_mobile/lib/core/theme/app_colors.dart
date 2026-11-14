import 'package:flutter/material.dart';

class AppColors {
  // Brand Colors - High trust Indian Retail Palette
  static const Color primary = Color(0xFF00695C); // Emerald / Deep Teal
  static const Color primaryLight = Color(0xFF439889);
  static const Color primaryDark = Color(0xFF003D33);

  static const Color secondary = Color(0xFFE65100); // Warm Indian Saffron / Amber
  static const Color secondaryLight = Color(0xFFFF833A);
  static const Color secondaryDark = Color(0xFFAC1900);

  // Status & Financial Indicators
  static const Color success = Color(0xFF2E7D32); // Paid / In Stock
  static const Color warning = Color(0xFFF57F17); // Low Stock / Partial Payment
  static const Color error = Color(0xFFC62828); // Overdue Udhar / Out of Stock / Cancelled
  static const Color udharDebit = Color(0xFFD32F2F); // Customer owes money
  static const Color udharCredit = Color(0xFF388E3C); // Payment received

  // Neutral Light
  static const Color backgroundLight = Color(0xFFF8F9FA);
  static const Color surfaceLight = Color(0xFFFFFFFF);
  static const Color borderLight = Color(0xFFE0E0E0);
  static const Color textPrimaryLight = Color(0xFF212121);
  static const Color textSecondaryLight = Color(0xFF757575);

  // Neutral Dark
  static const Color backgroundDark = Color(0xFF121212);
  static const Color surfaceDark = Color(0xFF1E1E1E);
  static const Color borderDark = Color(0xFF2C2C2C);
  static const Color textPrimaryDark = Color(0xFFEEEEEE);
  static const Color textSecondaryDark = Color(0xFF9E9E9E);
}

