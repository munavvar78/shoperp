import 'package:flutter/material.dart';

class AppStrings {
  final Map<String, String> _localizedValues;

  AppStrings(this._localizedValues);

  String get appTitle => _localizedValues['app_title'] ?? 'TrailFlow Retail';
  String get billing => _localizedValues['billing'] ?? 'Billing';
  String get quickBill => _localizedValues['quick_bill'] ?? 'Quick Bill';
  String get inventory => _localizedValues['inventory'] ?? 'Inventory';
  String get dashboard => _localizedValues['dashboard'] ?? 'Dashboard';
  String get reports => _localizedValues['reports'] ?? 'Reports';
  String get customers => _localizedValues['customers'] ?? 'Customers';
  String get udharLedger => _localizedValues['udhar_ledger'] ?? 'Udhar Khata';
  String get suppliers => _localizedValues['suppliers'] ?? 'Suppliers';
  String get expenses => _localizedValues['expenses'] ?? 'Expenses';
  String get settings => _localizedValues['settings'] ?? 'Settings';
  String get searchProduct => _localizedValues['search_product'] ?? 'Search name, SKU, or barcode...';
  String get scanBarcode => _localizedValues['scan_barcode'] ?? 'Scan Barcode';
  String get totalPayable => _localizedValues['total_payable'] ?? 'Total Payable';
  String get cash => _localizedValues['cash'] ?? 'Cash';
  String get upi => _localizedValues['upi'] ?? 'UPI QR';
  String get card => _localizedValues['card'] ?? 'Card';
  String get creditUdhar => _localizedValues['credit_udhar'] ?? 'Credit (Udhar)';
  String get saveAndPrint => _localizedValues['save_and_print'] ?? 'Save & Print';
  String get shareWhatsApp => _localizedValues['share_whatsapp'] ?? 'Share via WhatsApp';
  String get lowStockAlert => _localizedValues['low_stock_alert'] ?? 'Low Stock Alert';
  String get grossProfit => _localizedValues['gross_profit'] ?? 'Gross Profit';
  String get netProfit => _localizedValues['net_profit'] ?? 'Estimated Net Profit';
  String get todaySales => _localizedValues['today_sales'] ?? "Today's Sales";
  String get offlineMode => _localizedValues['offline_mode'] ?? 'Offline Mode (Transactions queued)';
  String get gstSummary => _localizedValues['gst_summary'] ?? 'GST Summary';
  String get addProduct => _localizedValues['add_product'] ?? 'Add Product';
  String get purchaseBill => _localizedValues['purchase_bill'] ?? 'Purchase Bill';
  String get paymentReminder => _localizedValues['payment_reminder'] ?? 'Send WhatsApp Reminder';
  String get staffManagement => _localizedValues['staff_management'] ?? 'Staff Management';
  String get quickPin => _localizedValues['quick_pin'] ?? 'Cashier Quick PIN';
  String get syncNow => _localizedValues['sync_now'] ?? 'Sync Now';

  static final Map<String, Map<String, String>> _translations = {
    'en': {
      'app_title': 'TrailFlow Retail',
      'billing': 'Billing',
      'quick_bill': 'Quick Bill',
      'inventory': 'Inventory',
      'dashboard': 'Dashboard',
      'reports': 'Reports',
      'customers': 'Customers',
      'udhar_ledger': 'Udhar Khata',
      'suppliers': 'Suppliers',
      'expenses': 'Expenses',
      'settings': 'Settings',
      'search_product': 'Search name, SKU, or barcode...',
      'scan_barcode': 'Scan Barcode',
      'total_payable': 'Total Payable',
      'cash': 'Cash',
      'upi': 'UPI QR',
      'card': 'Card',
      'credit_udhar': 'Credit (Udhar)',
      'save_and_print': 'Save & Print',
      'share_whatsapp': 'Share via WhatsApp',
      'low_stock_alert': 'Low Stock Alert',
      'gross_profit': 'Gross Profit',
      'net_profit': 'Estimated Net Profit',
      'today_sales': "Today's Sales",
      'offline_mode': 'Offline Mode (Transactions queued)',
      'gst_summary': 'GST Tax Summary',
      'add_product': 'Add Product',
      'purchase_bill': 'Record Purchase Bill',
      'payment_reminder': 'Send WhatsApp Reminder',
      'staff_management': 'Staff & Roles',
      'quick_pin': 'Cashier Terminal Quick PIN',
      'sync_now': 'Synchronize Data Now',
    },
    'hi': {
      'app_title': 'ट्रेल्फ़्लो रीटेल',
      'billing': 'बिलिंग',
      'quick_bill': 'तुरंत बिल',
      'inventory': 'स्टॉक',
      'dashboard': 'डैशबोर्ड',
      'reports': 'रिपोर्ट्स',
      'customers': 'ग्राहक',
      'udhar_ledger': 'उधार खाता',
      'suppliers': 'सप्लायर',
      'expenses': 'दुकान के खर्चे',
      'settings': 'सेटिंग्स',
      'search_product': 'सामान का नाम या बारकोड खोजें...',
      'scan_barcode': 'बारकोड स्कैन करें',
      'total_payable': 'कुल देय राशि',
      'cash': 'नकद',
      'upi': 'यूपीआई',
      'card': 'कार्ड',
      'credit_udhar': 'उधार (खाता)',
      'save_and_print': 'सेव और प्रिंट करें',
      'share_whatsapp': 'व्हाट्सएप पर भेजें',
      'low_stock_alert': 'कम स्टॉक चेतावनी',
      'gross_profit': 'सकल लाभ (ग्रॉस प्रॉफिट)',
      'net_profit': 'शुद्ध लाभ (नेट प्रॉफिट)',
      'today_sales': 'आज की कुल बिक्री',
      'offline_mode': 'ऑफ़लाइन मोड (डेटा बाद में सिंक होगा)',
      'gst_summary': 'जीएसटी टैक्स सारांश',
      'add_product': 'नया सामान जोड़ें',
      'purchase_bill': 'खरीद बिल दर्ज करें',
      'payment_reminder': 'व्हाट्सएप पर तगादा भेजें',
      'staff_management': 'कर्मचारी और भूमिकाएं',
      'quick_pin': 'कैशियर क्विक पिन',
      'sync_now': 'अभी डेटा सिंक करें',
    },
    'gu': {
      'app_title': 'ટ્રેલફ્લો રીટેલ',
      'billing': 'બિલિંગ',
      'quick_bill': 'ઝડપી બિલ',
      'inventory': 'સ્ટોક',
      'dashboard': 'ડેશબોર્ડ',
      'reports': 'રિપોર્ટ્સ',
      'customers': 'ગ્રાહકો',
      'udhar_ledger': 'ઉધાર ખાતું',
      'suppliers': 'વેપારી (સપ્લાયર)',
      'expenses': 'દુકાનનો ખર્ચ',
      'settings': 'સેટિંગ્સ',
      'search_product': 'સામાનનું નામ અથવા બારકોડ શોધો...',
      'scan_barcode': 'બારકોડ સ્કેન કરો',
      'total_payable': 'કુલ ચૂકવવાપાત્ર',
      'cash': 'રોકડ',
      'upi': 'યુપીઆઇ',
      'card': 'કાર્ડ',
      'credit_udhar': 'ઉધાર (ખાતું)',
      'save_and_print': 'સેવ અને પ્રિન્ટ કરો',
      'share_whatsapp': 'વોટ્સએપ પર મોકલો',
      'low_stock_alert': 'ઓછો સ્ટોક ચેતવણી',
      'gross_profit': 'કુલ નફો (ગ્રોસ)',
      'net_profit': 'ચોખ્ખો નફો (નેટ)',
      'today_sales': 'આજનું કુલ વેચાણ',
      'offline_mode': 'ઓફલાઇન મોડ (ડેટા પછી સિંક થશે)',
      'gst_summary': 'જીએસટી કર સારાંશ',
      'add_product': 'નવો સામાન ઉમેરો',
      'purchase_bill': 'ખરીદી બિલ નોંધો',
      'payment_reminder': 'વોટ્સએપ પર યાદી મોકલો',
      'staff_management': 'સ્ટાફ અને હોદ્દો',
      'quick_pin': 'કેશિયર ક્વિક પિન',
      'sync_now': 'હમણાં ડેટા સિંક કરો',
    },
  };

  static AppStrings of(BuildContext context) {
    final locale = Localizations.localeOf(context).languageCode;
    final map = _translations[locale] ?? _translations['en']!;
    return AppStrings(map);
  }
}
