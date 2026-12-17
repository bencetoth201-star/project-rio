namespace Rio.Handy
{
    // Presentation only. Catalog IDs and serialized assets remain valid for older saves.
    internal static class RioShopText
    {
        const string Loot = "Heist loot. Lands here by itself when you take it.";

        public static (string name, string copy) English(RioShopArtikel item) => item.Id switch
        {
            "kleidung_bota_couro" => ("Dock Boots", "Waxed leather and a deep tread for rainy nights."),
            "kleidung_chinelo" => ("Beach Slides", "Leave them by the door. Take the sand with you."),
            "kleidung_calca_social" => ("Evening Trousers", "A pressed crease and a high waist."),
            "kleidung_bermuda_praia" => ("Surf Shorts", "Quick-dry fabric for the last swim of the day."),
            "kleidung_bone_verde" => ("Forest Cap", "Low crown, curved brim, deep green cotton."),
            "kleidung_jaqueta_couro" => ("Moto Jacket", "Heavy leather with a soft lining."),
            "kleidung_calca_cargo" => ("Cargo Pants", "Reinforced knees and six pockets."),
            "kleidung_camisa_floral" => ("Palm Shirt", "A loose fit with a tropical leaf print."),
            "kleidung_moletom_morro" => ("Hilltop Hoodie", "Oversized fleece for breezy rooftops."),
            "kleidung_jeans_escura" => ("Ink Denim", "Straight leg, deep indigo wash."),
            "kleidung_relogio" => ("Silver Watch", "Brushed links and a silver dial."),
            "kleidung_regata_verde" => ("Green Tank", "Lightweight cotton for the midday heat."),
            "kleidung_oculos_escuros" => ("Sunset Shades", "Dark lenses for the glare off the bay."),
            "kleidung_corrente_dourada" => ("Gold Chain", "A bold link that catches the light."),
            "kleidung_tenis_corrida" => ("Road Runners", "Cushioned soles for long runs along the coast."),
            "kleidung_tenis_branco" => ("White Sneakers", "Fresh white canvas. Watch the puddles."),
            "imoveis_apartamento_copacabana" => ("Copacabana Flat", "Two blocks from the beach, with underground parking. Expect music after dark."),
            "imoveis_apartamento_tijuca" => ("Tijuca Apartment", "Two rooms on the third floor with a basement store."),
            "imoveis_cobertura_ipanema" => ("Ipanema Penthouse", "Watch the surf from a private roof terrace."),
            "imoveis_villa_lagoa" => ("Lagoa Villa", "A walled lakeside retreat with its own drive."),
            "imoveis_casa_icarai" => ("Icaraí House", "Across the bay in Niterói, with a workshop and storage."),
            "imoveis_casa_zona_norte" => ("North Side House", "A small home with a generous yard and garage."),
            "imoveis_sobrado_botafogo" => ("Botafogo Townhouse", "Two floors on a quiet side street."),
            "imoveis_kitnet_centro" => ("Centro Studio", "One room with a kitchenette overlooking the inner courtyard."),
            // Armas (Submundo)
            "armas_pistole" => ("Pistol", "Reliable nine millimetre."),
            "armas_schwerepistole" => ("Heavy Pistol", "Big calibre, few rounds."),
            "armas_maschinenpistole" => ("Machine Pistol", "Compact, fast, loud."),
            "armas_pumpschrotflinte" => ("Pump Shotgun", "For short distances."),
            "armas_sturmgewehr" => ("Assault Rifle", "Fully automatic, precise."),
            "armas_scharfschuetzengewehr" => ("Sniper Rifle", "With a scope."),
            "armas_maschinengewehr" => ("Machine Gun", "For the boss only."),
            "armas_munition_pistole" => ("Pistol Ammo", ""),
            "armas_munition_smg" => ("SMG Ammo", ""),
            "armas_munition_gewehr" => ("Rifle Ammo", ""),
            "armas_munition_scharf" => ("Sniper Ammo", ""),
            "armas_munition_schrot" => ("Shotgun Shells", ""),
            "armas_weste_leicht" => ("Light Vest", "Stops pistol rounds. Mostly."),
            "armas_weste_schwer" => ("Heavy Vest", "Full armour. Heavy, but safe."),
            // Hehler (Submundo)
            "hehler_beute_bargeld" => ("Marked Cash", Loot),
            "hehler_beute_bild" => ("Painting", Loot),
            "hehler_beute_champagner" => ("Champagne", Loot),
            "hehler_beute_edelstein" => ("Gemstone", Loot),
            "hehler_beute_gold" => ("Gold Bar", Loot),
            "hehler_beute_handy" => ("Phone", Loot),
            "hehler_beute_jademaske" => ("Jade Mask", Loot),
            "hehler_beute_kerzenleuchter" => ("Candelabra", Loot),
            "hehler_beute_krone" => ("Crown", Loot),
            "hehler_beute_kunst" => ("Artwork", Loot),
            "hehler_beute_laptop" => ("Laptop", Loot),
            "hehler_beute_safira" => ("Sapphire", Loot),
            "hehler_beute_schmuck" => ("Jewellery", Loot),
            "hehler_beute_skulptur" => ("Sculpture", Loot),
            "hehler_beute_tasche" => ("Designer Bag", Loot),
            "hehler_beute_uhr" => ("Luxury Watch", Loot),
            "hehler_beute_wein" => ("Wine Bottles", Loot),
            "hehler_beute_zigarren" => ("Cigar Box", Loot),
            "hehler_drogen_brick" => ("Brick", "Pressed block from your inventory."),
            "hehler_drogen_pillen" => ("Pills", "A pack from your inventory."),
            "hehler_wert_armbanduhr" => ("Wristwatch", "Heavy, golden, probably real."),
            "hehler_wert_goldkette" => ("Gold Chain", "Snatched in Lapa. Do not wear."),
            "hehler_wert_smartphone" => ("Smartphone", "Locked, but the parts are worth something."),
            "hehler_wert_sonnenbrille" => ("Sunglasses", "Designer shades from the beach."),
            "hehler_wert_zigarre" => ("Cigar", "Cuban, from your inventory."),
            _ => (item.anzeigeName, item.beschreibung)
        };

        public static string Tab(string label) => label switch
        {
            "Oberteile" => "Tops", "Hosen" => "Bottoms", "Schuhe" => "Shoes",
            "Accessoires" => "Accessories", "Kleiderschrank" => "Wardrobe",
            "Apartamentos" => "Apartments", "Casas" => "Houses", "Luxo" => "Luxury",
            "Meine Häuser" => "My homes",
            "Pistolen" => "Pistols", "Gewehre" => "Rifles", "Munition" => "Ammo", "Westen" => "Armour",
            "Beute" => "Loot", "Drogen" => "Drugs", "Wertsachen" => "Valuables",
            "Aktien" => "Stocks", "Krypto" => "Crypto", "Depot" => "Portfolio", _ => label
        };
    }
}
