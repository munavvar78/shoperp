import 'dart:typed_data';
import 'package:dio/dio.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class UnitModel {
  final String id;
  final String name;
  final String symbol;
  final String baseType;
  final double conversionFactor;

  UnitModel({
    required this.id,
    required this.name,
    required this.symbol,
    required this.baseType,
    this.conversionFactor = 1.0,
  });

  bool get isLooseUnit {
    final s = symbol.trim().toLowerCase();
    return s == 'kg' || s == 'l';
  }

  factory UnitModel.fromJson(Map<String, dynamic> json) {
    return UnitModel(
      id: json['id']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      symbol: json['symbol']?.toString() ?? 'pcs',
      baseType: json['baseType']?.toString() ?? 'Piece',
      conversionFactor: (json['conversionFactor'] as num?)?.toDouble() ?? 1.0,
    );
  }
}

class ProductImageSuggestionModel {
  final String title;
  final String source;
  final String imageUrl;
  final String category;

  ProductImageSuggestionModel({
    required this.title,
    required this.source,
    required this.imageUrl,
    required this.category,
  });

  factory ProductImageSuggestionModel.fromJson(Map<String, dynamic> json) {
    return ProductImageSuggestionModel(
      title: json['title']?.toString() ?? 'Suggested Photo',
      source: json['source']?.toString() ?? 'AI',
      imageUrl: json['imageUrl']?.toString() ?? '',
      category: json['category']?.toString() ?? 'General',
    );
  }
}

class ProductModel {
  final String id;
  final String name;
  final String barcode;
  final String sku;
  final String? brand;
  final String? hsnCode;
  final double sellingPrice;
  final double purchasePrice;
  final double mrp;
  final double currentStock;
  final double minStockAlertLevel;
  final bool isLowStock;
  final String? categoryName;
  final String? unitId;
  final String unitSymbol;
  final double taxRatePercentage;
  final String? imageUrl;

  ProductModel({
    required this.id,
    required this.name,
    required this.barcode,
    required this.sku,
    this.brand,
    this.hsnCode,
    required this.sellingPrice,
    required this.purchasePrice,
    required this.mrp,
    required this.currentStock,
    required this.minStockAlertLevel,
    required this.isLowStock,
    this.categoryName,
    this.unitId,
    this.unitSymbol = 'pcs',
    this.taxRatePercentage = 0.0,
    this.imageUrl,
  });

  bool get isOutOfStock => currentStock <= 0;

  bool get isLooseUnit {
    final s = unitSymbol.trim().toLowerCase();
    return s == 'kg' || s == 'l';
  }

  factory ProductModel.fromJson(Map<String, dynamic> json) {
    final stock = (json['currentStock'] as num?)?.toDouble() ?? 0.0;
    final minAlert = (json['minStockAlertLevel'] as num?)?.toDouble() ?? 0.0;
    final isLow = json['isLowStock'] as bool? ?? (stock <= minAlert);

    return ProductModel(
      id: json['id']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      barcode: json['barcode']?.toString() ?? '',
      sku: json['sku']?.toString() ?? '',
      brand: json['brand']?.toString(),
      hsnCode: json['hsnCode']?.toString(),
      sellingPrice: (json['sellingPrice'] as num?)?.toDouble() ?? 0.0,
      purchasePrice: (json['purchasePrice'] as num?)?.toDouble() ?? 0.0,
      mrp: (json['mrp'] as num?)?.toDouble() ?? 0.0,
      currentStock: stock,
      minStockAlertLevel: minAlert,
      isLowStock: isLow,
      categoryName: json['categoryName']?.toString() ?? json['category']?['name']?.toString(),
      unitId: json['unitId']?.toString() ?? json['unit']?['id']?.toString(),
      unitSymbol: json['unitSymbol']?.toString() ?? json['unit']?['symbol']?.toString() ?? 'pcs',
      taxRatePercentage: (json['taxRatePercentage'] as num?)?.toDouble() ?? (json['taxRate']?['ratePercentage'] as num?)?.toDouble() ?? 0.0,
      imageUrl: json['imageUrl']?.toString(),
    );
  }
}

class ProductRepository {
  final ApiClient _apiClient;

  ProductRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<List<UnitModel>> getUnits() async {
    try {
      final response = await _apiClient.dio.get(ApiConstants.units);
      final raw = (response.data as List<dynamic>?) ?? [];
      return raw
          .map((item) => UnitModel.fromJson(item as Map<String, dynamic>))
          .toList();
    } catch (_) {
      return [];
    }
  }

  Future<List<ProductModel>> getProducts({String? search, bool? isLowStock}) async {
    try {
      final queryParams = <String, dynamic>{
        'page': 1,
        'pageSize': 100,
      };

      if (search != null && search.trim().isNotEmpty) {
        queryParams['search'] = search.trim();
      }
      if (isLowStock == true) {
        queryParams['isLowStock'] = true;
      }

      final response = await _apiClient.dio.get(
        ApiConstants.products,
        queryParameters: queryParams,
      );

      final data = response.data;
      final items = (data['items'] as List<dynamic>?) ?? [];
      return items.map((item) => ProductModel.fromJson(item as Map<String, dynamic>)).toList();
    } catch (_) {
      return [];
    }
  }

  Future<({bool isSuccess, String? error})> createProductWithMessage({
    required String name,
    required String barcode,
    required double sellingPrice,
    required double purchasePrice,
    required double initialStock,
    required double minStockAlertLevel,
    String? unitId,
    String? brand,
    String? hsnCode,
    String? imageUrl,
  }) async {
    if (initialStock < 0) {
      return (isSuccess: false, error: 'Initial stock cannot be negative.');
    }

    try {
      final response = await _apiClient.dio.post(
        ApiConstants.products,
        data: {
          'name': name.trim(),
          'barcode': barcode.trim(),
          'sku': barcode.trim(),
          'brand': brand?.trim() ?? 'General',
          'hsnCode': hsnCode?.trim() ?? '1905',
          if (unitId != null && unitId.trim().isNotEmpty) 'unitId': unitId.trim(),
          'sellingPrice': sellingPrice,
          'purchasePrice': purchasePrice,
          'mrp': sellingPrice,
          'initialStock': initialStock,
          'minStockAlertLevel': minStockAlertLevel,
          if (imageUrl != null && imageUrl.trim().isNotEmpty) 'imageUrl': imageUrl.trim(),
        },
      );
      if (response.statusCode == 200 || response.statusCode == 201) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Unexpected status: ${response.statusCode}');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to add product'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<bool> createProduct({
    required String name,
    required String barcode,
    required double sellingPrice,
    required double purchasePrice,
    required double initialStock,
    required double minStockAlertLevel,
    String? unitId,
    String? brand,
    String? hsnCode,
    String? imageUrl,
  }) async {
    final result = await createProductWithMessage(
      name: name,
      barcode: barcode,
      sellingPrice: sellingPrice,
      purchasePrice: purchasePrice,
      initialStock: initialStock,
      minStockAlertLevel: minStockAlertLevel,
      unitId: unitId,
      brand: brand,
      hsnCode: hsnCode,
      imageUrl: imageUrl,
    );
    return result.isSuccess;
  }

  Future<({bool isSuccess, String? error})> updateProduct({
    required String id,
    required String name,
    required String barcode,
    required double sellingPrice,
    required double purchasePrice,
    required double minStockAlertLevel,
    String? unitId,
    String? brand,
    String? hsnCode,
    String? imageUrl,
  }) async {
    try {
      final response = await _apiClient.dio.put(
        '${ApiConstants.products}/$id',
        data: {
          'name': name.trim(),
          'barcode': barcode.trim(),
          'sku': barcode.trim(),
          'brand': brand?.trim(),
          'hsnCode': hsnCode?.trim(),
          if (unitId != null && unitId.trim().isNotEmpty) 'unitId': unitId.trim(),
          'sellingPrice': sellingPrice,
          'purchasePrice': purchasePrice,
          'mrp': sellingPrice,
          'minStockAlertLevel': minStockAlertLevel,
          if (imageUrl != null && imageUrl.trim().isNotEmpty) 'imageUrl': imageUrl.trim(),
        },
      );
      if (response.statusCode == 200) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Unexpected status: ${response.statusCode}');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to update product'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<List<ProductImageSuggestionModel>> suggestProductImages(String productName) async {
    if (productName.trim().isEmpty) return [];
    try {
      final response = await _apiClient.dio.get(
        ApiConstants.suggestProductImage,
        queryParameters: {'name': productName.trim()},
      );
      final data = response.data;
      final list = (data['suggestions'] as List<dynamic>?) ?? [];
      return list
          .map((item) => ProductImageSuggestionModel.fromJson(item as Map<String, dynamic>))
          .where((s) => s.imageUrl.isNotEmpty)
          .toList();
    } catch (_) {
      return [];
    }
  }

  Future<({bool isSuccess, String? imageUrl, String? error})> uploadProductImage(
    Uint8List bytes,
    String fileName,
  ) async {
    try {
      final formData = FormData.fromMap({
        'file': MultipartFile.fromBytes(bytes, filename: fileName),
      });
      final response = await _apiClient.dio.post(
        ApiConstants.uploadProductImage,
        data: formData,
        options: Options(contentType: 'multipart/form-data'),
      );
      final url = response.data?['imageUrl']?.toString();
      if (response.statusCode == 200 && url != null && url.isNotEmpty) {
        return (isSuccess: true, imageUrl: url, error: null);
      }
      return (isSuccess: false, imageUrl: null, error: 'Image upload failed');
    } on DioException catch (e) {
      return (isSuccess: false, imageUrl: null, error: _extractError(e, 'Image upload failed'));
    } catch (e) {
      return (isSuccess: false, imageUrl: null, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> adjustStockWithMessage({
    required String productId,
    required double quantity,
    required String notes,
  }) async {
    try {
      final response = await _apiClient.dio.post(
        ApiConstants.adjustStock,
        data: {
          'productId': productId,
          'movementType': quantity >= 0 ? 5 : 6, // 5 = AdjustmentUp, 6 = AdjustmentDown
          'quantity': quantity.abs(),
          'notes': notes,
        },
      );
      if (response.statusCode == 200) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Unexpected status: ${response.statusCode}');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to update stock'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<bool> adjustStock({
    required String productId,
    required double quantity,
    required String notes,
  }) async {
    final result = await adjustStockWithMessage(
      productId: productId,
      quantity: quantity,
      notes: notes,
    );
    return result.isSuccess;
  }

  String _extractError(DioException e, String fallback) {
    final data = e.response?.data;
    if (data is Map) {
      final msg = data['error']?.toString() ?? data['detail']?.toString() ?? data['title']?.toString();
      if (msg != null && msg.isNotEmpty) return msg;
    }
    if (e.response?.statusCode == 403) {
      return 'Permission denied (requires Owner, Manager, or Inventory Manager role).';
    }
    return e.message ?? fallback;
  }
}
