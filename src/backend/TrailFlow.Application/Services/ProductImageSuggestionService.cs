namespace TrailFlow.Application.Services;

public record ProductImageSuggestion(
    string Title,
    string Source,
    string ImageUrl,
    string Category);

public record ProductImageSuggestionResponse(
    string Query,
    string MatchedTerm,
    string DetectedCategory,
    List<ProductImageSuggestion> Suggestions);

public static class ProductImageSuggestionService
{
    private record CatalogVisualRule(
        string CanonicalName,
        string Category,
        string[] Keywords,
        (string Title, string Url)[] Photos);

    // Multilingual (English + Hindi/Hinglish + Gujarati) Indian Retail Visual Dictionary
    private static readonly CatalogVisualRule[] Rules =
    [
        new("White Sugar (Chini)", "Groceries & Staples",
            ["sugar", "chini", "cheeni", "shakkar", "khand", "khandi", "mishri", "jaggery", "gud"],
            [
                ("Refined White Sugar (Chini)", "https://images.unsplash.com/photo-1581441363689-1f3c3c414635?auto=format&fit=crop&w=400&q=80"),
                ("Sugar Crystals Bowl", "https://images.unsplash.com/photo-1622484212850-eb596d769edc?auto=format&fit=crop&w=400&q=80"),
                ("Organic Brown Sugar / Gud", "https://images.unsplash.com/photo-1563227812-0ea4c22e6cc8?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Wheat Flour (Atta)", "Groceries & Staples",
            ["atta", "aata", "flour", "wheat", "maida", "besan", "suji", "rava", "aashirvaad", "chakki"],
            [
                ("Whole Wheat Atta Pack", "https://images.unsplash.com/photo-1574323347407-f5e1ad6d020b?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Chakki Flour", "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Basmati Rice (Chawal)", "Groceries & Staples",
            ["rice", "chawal", "basmati", "chokha", "poha", "india gate", "sona masoori"],
            [
                ("Premium Basmati Rice", "https://images.unsplash.com/photo-1586201375761-83865001e31c?auto=format&fit=crop&w=400&q=80"),
                ("White Rice Grains", "https://images.unsplash.com/photo-1536304993881-ff6e9eefa2a6?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Salt (Namak)", "Groceries & Staples",
            ["salt", "namak", "mithu", "tata salt", "sendha"],
            [
                ("Iodized Crystal Salt", "https://images.unsplash.com/photo-1518110925495-5fe2fda0442c?auto=format&fit=crop&w=400&q=80"),
                ("Sea Salt Bowl", "https://images.unsplash.com/photo-1626197031507-c17099753214?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Cooking Oil (Tel)", "Groceries & Staples",
            ["oil", "tel", "sunflower", "mustard", "sarson", "groundnut", "fortune", "refined", "ghee"],
            [
                ("Refined Cooking Oil Bottle", "https://images.unsplash.com/photo-1474979266404-7eaacbcd87c5?auto=format&fit=crop&w=400&q=80"),
                ("Golden Pure Oil / Ghee", "https://images.unsplash.com/photo-1620706857370-e1b9770e8bb1?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Butter & Dairy (Makkhan / Doodh)", "Dairy & Bakery",
            ["butter", "makkhan", "amul", "milk", "doodh", "dudh", "paneer", "cheese", "curd", "dahi"],
            [
                ("Fresh Table Butter", "https://images.unsplash.com/photo-1589985270826-4b7bb135bc9d?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Milk & Dairy", "https://images.unsplash.com/photo-1550583724-b2692b85b150?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Tea & Coffee (Chai)", "Snacks & Beverages",
            ["tea", "chai", "cha", "patti", "coffee", "nescafe", "bru", "red label", "taj mahal"],
            [
                ("Indian Masala Tea (Chai)", "https://images.unsplash.com/photo-1544787219-7f47ccb76574?auto=format&fit=crop&w=400&q=80"),
                ("Roasted Coffee Beans & Jar", "https://images.unsplash.com/photo-1559056199-641a0ac8b55e?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Noodles & Pasta (Maggi)", "Snacks & Beverages",
            ["maggi", "noodles", "noodle", "pasta", "yippee", "chowmein", "macaroni"],
            [
                ("Instant Masala Noodles", "https://images.unsplash.com/photo-1612929633738-8fe44f7ec841?auto=format&fit=crop&w=400&q=80"),
                ("Dry Pasta & Noodles", "https://images.unsplash.com/photo-1551462147-ff29053bfc14?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Biscuits & Bakery", "Snacks & Beverages",
            ["biscuit", "biscuits", "parle", "cookie", "cookies", "britannia", "oreo", "rusk", "khari", "bread", "pav"],
            [
                ("Crispy Gold Biscuits", "https://images.unsplash.com/photo-1558961363-fa8fdf82db35?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Bakery Bread & Cookies", "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Pulses & Lentils (Dal)", "Groceries & Staples",
            ["dal", "daal", "toor", "tuvar", "moong", "masoor", "chana", "urad", "rajma", "chole", "lentil", "pulses"],
            [
                ("Assorted Indian Dal & Pulses", "https://images.unsplash.com/photo-1585996746458-595c686e1e9e?auto=format&fit=crop&w=400&q=80"),
                ("Yellow Lentils Bowl", "https://images.unsplash.com/photo-1612257416648-ee7a6c533b4f?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Spices & Masala", "Groceries & Staples",
            ["masala", "spice", "spices", "haldi", "turmeric", "mirch", "chilli", "jeera", "cumin", "dhaniya", "garam", "mdh", "everest"],
            [
                ("Indian Spices & Masala", "https://images.unsplash.com/photo-1596040033229-a9821ebd058d?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Ground Spices", "https://images.unsplash.com/photo-1532336414038-cf19250c5757?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Soap & Personal Care (Sabun)", "Personal Care & Home",
            ["soap", "sabun", "dettol", "lux", "lifebuoy", "dove", "shampoo", "toothpaste", "colgate", "brush", "detergent", "surf", "rin", "tide"],
            [
                ("Bathing Soap Bar", "https://images.unsplash.com/photo-1600857544200-b2f666a9a2ec?auto=format&fit=crop&w=400&q=80"),
                ("Personal Care Essentials", "https://images.unsplash.com/photo-1556228720-195a672e8a03?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Snacks, Chips & Namkeen", "Snacks & Beverages",
            ["chips", "lays", "kurkure", "namkeen", "bhujia", "haldiram", "balaji", "mixture", "sev", "wafers", "popcorn"],
            [
                ("Crispy Potato Chips", "https://images.unsplash.com/photo-1566478989037-eec170784d0b?auto=format&fit=crop&w=400&q=80"),
                ("Savory Snacks & Namkeen", "https://images.unsplash.com/photo-1599490659213-e2b9527bd087?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Beverages & Cold Drinks", "Snacks & Beverages",
            ["coke", "cola", "pepsi", "sprite", "thumbs", "fanta", "juice", "mango", "maaza", "frooti", "water", "bisleri", "soda", "drink"],
            [
                ("Chilled Soft Drink Bottle", "https://images.unsplash.com/photo-1622483767028-3f66f32aef97?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Fruit Juice", "https://images.unsplash.com/photo-1600271886742-f049cd451bba?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Chocolates & Sweets", "Snacks & Beverages",
            ["chocolate", "cadbury", "dairy milk", "kitkat", "munch", "perk", "candy", "toffee", "mithai", "sweet"],
            [
                ("Rich Milk Chocolate Bar", "https://images.unsplash.com/photo-1549007994-cb92caebd54b?auto=format&fit=crop&w=400&q=80"),
                ("Assorted Sweets & Chocolates", "https://images.unsplash.com/photo-1511381939415-e44015466834?auto=format&fit=crop&w=400&q=80")
            ]),
        new("Dry Fruits & Nuts", "Groceries & Staples",
            ["almond", "badam", "cashew", "kaju", "raisin", "kishmish", "pista", "walnut", "akhrot", "dry fruit", "peanut", "sing"],
            [
                ("Premium Dry Fruits & Nuts", "https://images.unsplash.com/photo-1508061253366-f7da158b6d46?auto=format&fit=crop&w=400&q=80"),
                ("Fresh Almonds & Cashews", "https://images.unsplash.com/photo-1599599810769-bcde5a160d32?auto=format&fit=crop&w=400&q=80")
            ])
    ];

    public static ProductImageSuggestionResponse SuggestImages(string productName)
    {
        var query = (productName ?? string.Empty).Trim();
        var lower = query.ToLowerInvariant();
        var suggestions = new List<ProductImageSuggestion>();

        CatalogVisualRule? matchedRule = null;
        string matchedKeyword = query;

        foreach (var rule in Rules)
        {
            var hit = rule.Keywords.FirstOrDefault(k => lower.Contains(k, StringComparison.OrdinalIgnoreCase));
            if (hit != null)
            {
                matchedRule = rule;
                matchedKeyword = hit;
                break;
            }
        }

        string detectedCategory = matchedRule?.Category ?? "General Retail";
        string promptSubject = matchedRule != null
            ? $"{query} ({matchedRule.CanonicalName})"
            : (string.IsNullOrWhiteSpace(query) ? "indian grocery retail product" : query);

        // 1. Curated verified product photos (instant load, zero latency)
        if (matchedRule != null)
        {
            foreach (var (title, url) in matchedRule.Photos)
            {
                suggestions.Add(new ProductImageSuggestion(
                    title,
                    "AI Smart Match",
                    url,
                    matchedRule.Category));
            }
        }

        // 2. Dynamic AI-generated studio product photo tailored to the exact product name (including Hindi/Hinglish!)
        var encodedPrompt = Uri.EscapeDataString(
            $"clean studio product photography of {promptSubject}, indian grocery retail item, white background, high resolution, commercial lighting");
        var aiGeneratedUrl = $"https://image.pollinations.ai/prompt/{encodedPrompt}?width=400&height=400&nologo=true";

        suggestions.Add(new ProductImageSuggestion(
            $"AI Studio Photo: {(string.IsNullOrWhiteSpace(query) ? "Product" : query)}",
            "AI Generated",
            aiGeneratedUrl,
            detectedCategory));

        // 3. Fallback general grocery shelf option if no specific keyword rule matched
        if (matchedRule == null)
        {
            suggestions.Add(new ProductImageSuggestion(
                "Retail Grocery Product",
                "Catalog Default",
                "https://images.unsplash.com/photo-1542838132-92c53300491e?auto=format&fit=crop&w=400&q=80",
                "General Retail"));
        }

        return new ProductImageSuggestionResponse(
            query,
            matchedKeyword,
            detectedCategory,
            suggestions);
    }

    public static string GetDefaultImageUrl(string productName)
    {
        var result = SuggestImages(productName);
        return result.Suggestions[0].ImageUrl;
    }
}

