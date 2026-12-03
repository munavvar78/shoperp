import 'package:dio/dio.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class StaffMemberModel {
  final String userId;
  final String phoneNumber;
  final String fullName;
  final String? email;
  final int role; // 1=Owner, 2=Manager, 3=Cashier, 4=InventoryManager
  final bool isActive;
  final bool hasQuickPin;
  final DateTime createdAtUtc;

  StaffMemberModel({
    required this.userId,
    required this.phoneNumber,
    required this.fullName,
    this.email,
    required this.role,
    required this.isActive,
    required this.hasQuickPin,
    required this.createdAtUtc,
  });

  String get roleLabel => switch (role) {
        1 => 'Owner',
        2 => 'Manager',
        3 => 'Cashier',
        4 => 'Inventory Manager',
        _ => 'Staff',
      };

  factory StaffMemberModel.fromJson(Map<String, dynamic> json) {
    final rawRole = json['role'];
    int parsedRole = 3;
    if (rawRole is num) {
      parsedRole = rawRole.toInt();
    } else if (rawRole is String) {
      parsedRole = switch (rawRole.toLowerCase()) {
        'owner' => 1,
        'manager' => 2,
        'inventorymanager' => 4,
        _ => 3,
      };
    }

    return StaffMemberModel(
      userId: json['userId']?.toString() ?? '',
      phoneNumber: json['phoneNumber']?.toString() ?? '',
      fullName: json['fullName']?.toString() ?? '',
      email: json['email']?.toString(),
      role: parsedRole,
      isActive: json['isActive'] as bool? ?? true,
      hasQuickPin: json['hasQuickPin'] as bool? ?? false,
      createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
    );
  }
}

class ExpenseCategoryModel {
  final String id;
  final String name;
  final String? description;

  ExpenseCategoryModel({
    required this.id,
    required this.name,
    this.description,
  });

  factory ExpenseCategoryModel.fromJson(Map<String, dynamic> json) {
    return ExpenseCategoryModel(
      id: json['id']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      description: json['description']?.toString(),
    );
  }
}

class ExpenseItemModel {
  final String id;
  final String categoryName;
  final String title;
  final double amount;
  final String paymentMode;
  final String? description;
  final DateTime expenseDate;

  ExpenseItemModel({
    required this.id,
    required this.categoryName,
    required this.title,
    required this.amount,
    required this.paymentMode,
    this.description,
    required this.expenseDate,
  });

  factory ExpenseItemModel.fromJson(Map<String, dynamic> json) {
    return ExpenseItemModel(
      id: json['id']?.toString() ?? '',
      categoryName: json['categoryName']?.toString() ?? 'General',
      title: json['title']?.toString() ?? '',
      amount: (json['amount'] as num?)?.toDouble() ?? 0.0,
      paymentMode: json['paymentMode']?.toString() ?? 'Cash',
      description: json['description']?.toString(),
      expenseDate: DateTime.tryParse(json['expenseDate']?.toString() ?? '') ?? DateTime.now(),
    );
  }
}

class StaffAndExpenseRepository {
  final ApiClient _apiClient;

  StaffAndExpenseRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<({List<StaffMemberModel> items, String? error})> getStaff() async {
    try {
      final res = await _apiClient.dio.get(ApiConstants.staff);
      final raw = (res.data as List<dynamic>?) ?? [];
      return (
        items: raw.map((e) => StaffMemberModel.fromJson(e as Map<String, dynamic>)).toList(),
        error: null,
      );
    } on DioException catch (e) {
      return (items: <StaffMemberModel>[], error: _extractError(e, 'Failed to load staff'));
    } catch (e) {
      return (items: <StaffMemberModel>[], error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> inviteStaff({
    required String fullName,
    required String phoneNumber,
    required int role,
    String? email,
  }) async {
    try {
      final res = await _apiClient.dio.post(
        ApiConstants.staff,
        data: {
          'fullName': fullName.trim(),
          'phoneNumber': phoneNumber.trim(),
          'role': role,
          if (email != null && email.trim().isNotEmpty) 'email': email.trim(),
        },
      );
      if (res.statusCode == 200 || res.statusCode == 201) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Could not add staff member');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Could not add staff member'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> updateStaffRole({
    required String userId,
    required int role,
    required bool isActive,
  }) async {
    try {
      final res = await _apiClient.dio.put(
        '${ApiConstants.staff}/$userId/role',
        data: {'role': role, 'isActive': isActive},
      );
      return res.statusCode == 200
          ? (isSuccess: true, error: null)
          : (isSuccess: false, error: 'Failed to update staff role');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to update staff role'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> setQuickPin({
    required String userId,
    required String quickPin,
  }) async {
    try {
      final res = await _apiClient.dio.post(
        '${ApiConstants.staff}/$userId/quick-pin',
        data: {'quickPin': quickPin.trim()},
      );
      return res.statusCode == 200
          ? (isSuccess: true, error: null)
          : (isSuccess: false, error: 'Failed to set Quick PIN');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to set Quick PIN'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({List<ExpenseCategoryModel> items, String? error})> getExpenseCategories() async {
    try {
      final res = await _apiClient.dio.get(ApiConstants.expenseCategories);
      final raw = (res.data as List<dynamic>?) ?? [];
      return (
        items: raw.map((e) => ExpenseCategoryModel.fromJson(e as Map<String, dynamic>)).toList(),
        error: null,
      );
    } on DioException catch (e) {
      return (items: <ExpenseCategoryModel>[], error: _extractError(e, 'Failed to load categories'));
    } catch (e) {
      return (items: <ExpenseCategoryModel>[], error: e.toString());
    }
  }

  Future<({bool isSuccess, String? id, String? error})> createExpenseCategory(String name, {String? description}) async {
    try {
      final res = await _apiClient.dio.post(
        ApiConstants.expenseCategories,
        data: {'name': name.trim(), 'description': description?.trim()},
      );
      if (res.statusCode == 200 || res.statusCode == 201) {
        return (isSuccess: true, id: res.data['id']?.toString(), error: null);
      }
      return (isSuccess: false, id: null, error: 'Failed to create category');
    } on DioException catch (e) {
      return (isSuccess: false, id: null, error: _extractError(e, 'Failed to create category'));
    } catch (e) {
      return (isSuccess: false, id: null, error: e.toString());
    }
  }

  Future<({List<ExpenseItemModel> items, String? error})> getExpenses() async {
    try {
      final res = await _apiClient.dio.get(
        ApiConstants.expenses,
        queryParameters: {'page': 1, 'pageSize': 100},
      );
      final raw = (res.data['items'] as List<dynamic>?) ?? [];
      return (
        items: raw.map((e) => ExpenseItemModel.fromJson(e as Map<String, dynamic>)).toList(),
        error: null,
      );
    } on DioException catch (e) {
      return (items: <ExpenseItemModel>[], error: _extractError(e, 'Failed to load expenses'));
    } catch (e) {
      return (items: <ExpenseItemModel>[], error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> createExpense({
    required String categoryId,
    required String title,
    required double amount,
    required int paymentMode, // 1=Cash, 2=UPI, 3=Card
    String? description,
  }) async {
    try {
      final res = await _apiClient.dio.post(
        ApiConstants.expenses,
        data: {
          'expenseCategoryId': categoryId,
          'title': title.trim(),
          'amount': amount,
          'paymentMode': paymentMode,
          'description': description?.trim(),
        },
      );
      if (res.statusCode == 200 || res.statusCode == 201) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Failed to add expense');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to add expense'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  String _extractError(DioException e, String fallback) {
    final data = e.response?.data;
    if (data is Map) {
      final msg = data['error']?.toString() ?? data['detail']?.toString();
      if (msg != null && msg.isNotEmpty) return msg;
    }
    if (e.response?.statusCode == 403) {
      return 'Only Shop Owner or Manager has permission for this action.';
    }
    return e.message ?? fallback;
  }
}

