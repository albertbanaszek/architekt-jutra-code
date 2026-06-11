using Aj.Api.Users;

namespace Aj.Api.Data;

/// <summary>
/// Dane przykładowe — odpowiednik Liquibase 003-insert-sample-data
/// (5 kategorii + 14 produktów). Stałe ID dla determinizmu seedu.
/// Stosowane przez HasData w migracji (OnModelCreating-time seeding EF).
/// </summary>
public static class SeedData
{
    // Kind=Unspecified — kolumny to "timestamp without time zone" (zgodność z Java).
    public static readonly DateTime SeedTime = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    public sealed record CategorySeed(long Id, string Name, string Description);
    public sealed record ProductSeed(
        long Id, string Name, string Description, string PhotoUrl,
        decimal Price, string Sku, long CategoryId);

    public sealed record UserSeed(long Id, string Username, string PasswordHash, Permission[] Permissions);

    /// <summary>
    /// Userzy — odpowiednik Liquibase 008-seed-users (context dev).
    /// Hashe BCrypt $2b$ SKOPIOWANE z migracji Javy — te same hasła zadziałają po obu stronach.
    /// </summary>
    public static readonly UserSeed[] Users =
    [
        new(1, "viewer", "$2b$10$pFtf9GpDPxg5LFpJQzaPTupktdcoZ19j7RFIfxwwEEE8On2jXW0Ie",
            [Permission.READ]),
        new(2, "editor", "$2b$10$L3aaFyIeCFm9GuTkmEOIW.ugjJWWp8oHwC67BReVpSQyCzN8KAxqu",
            [Permission.READ, Permission.EDIT]),
        new(3, "admin", "$2b$10$ZOxSKoTFDBfoGi6GCkRuZuKInCADEKJfpyOQQSkgJjOZpPgWLNUqO",
            [Permission.READ, Permission.EDIT, Permission.PLUGIN_MANAGEMENT]),
    ];

    public static readonly CategorySeed[] Categories =
    [
        new(1, "Televisions", "Smart TVs, OLED, QLED, and LED displays for home entertainment"),
        new(2, "Audio Systems", "Soundbars, speakers, and home theater audio equipment"),
        new(3, "Smart Home", "Smart assistants, hubs, sensors, and connected home devices"),
        new(4, "Networking", "Routers, mesh systems, range extenders, and network switches"),
        new(5, "Home Appliances", "Robot vacuums, air purifiers, and smart kitchen appliances"),
    ];

    public static readonly ProductSeed[] Products =
    [
        // Televisions (1)
        new(1, "LG C4 65\" OLED evo 4K Smart TV", "Self-lit OLED pixels with α9 Gen7 AI Processor, Dolby Vision and Dolby Atmos, webOS 24, 120Hz refresh rate with NVIDIA G-SYNC and AMD FreeSync support", "https://placehold.co/600x400/1a1a2e/e94560?text=LG+C4+65+OLED", 1799.99m, "TV-LG-C4-65", 1),
        new(2, "Samsung 55\" S90D OLED 4K Smart TV", "OLED HDR+ with NQ4 AI Gen2 Processor, Motion Xcelerator 144Hz, Object Tracking Sound Lite, built-in Samsung Gaming Hub and SmartThings", "https://placehold.co/600x400/1a1a2e/e94560?text=Samsung+S90D+55+OLED", 1299.99m, "TV-SAM-S90D-55", 1),
        new(3, "Sony Bravia 7 75\" Mini LED 4K Smart TV", "XR Processor with XR Backlight Master Drive, Mini LED with local dimming, Google TV, BRAVIA XR TRILUMINOS PRO display, HDMI 2.1 with 4K/120fps", "https://placehold.co/600x400/1a1a2e/e94560?text=Sony+Bravia+7+75", 2199.99m, "TV-SNY-BR7-75", 1),
        // Audio Systems (2)
        new(4, "Sonos Arc Soundbar", "Premium smart soundbar with Dolby Atmos, 11 high-performance drivers including upward-firing speakers, Trueplay tuning, Apple AirPlay 2 and voice control", "https://placehold.co/600x400/0f3460/e94560?text=Sonos+Arc", 899.00m, "AUD-SNS-ARC", 2),
        new(5, "Bose Smart Soundbar 700", "Sleek soundbar with built-in voice assistants, ADAPTiQ audio calibration, Bose SimpleSync, Wi-Fi and Bluetooth, HDMI eARC connectivity", "https://placehold.co/600x400/0f3460/e94560?text=Bose+Soundbar+700", 799.00m, "AUD-BOSE-SB700", 2),
        new(6, "KEF LS50 Wireless II Bookshelf Speakers", "Hi-Fi active bookshelf speakers with Uni-Q driver array, built-in DAC and amplification, Wi-Fi, Bluetooth, HDMI, MQA decoding, and Roon Ready", "https://placehold.co/600x400/0f3460/e94560?text=KEF+LS50+Wireless+II", 2499.99m, "AUD-KEF-LS50W2", 2),
        // Smart Home (3)
        new(7, "Amazon Echo Hub 8\" Smart Home Control Panel", "Wall-mountable 8-inch touchscreen for smart home control, built-in Zigbee and Matter hub, Alexa voice assistant, customizable dashboard with widgets", "https://placehold.co/600x400/16213e/0dcaf0?text=Echo+Hub+8", 179.99m, "SH-AMZ-ECHOHUB", 3),
        new(8, "Philips Hue Starter Kit E26", "Smart lighting starter kit with 4 color-capable A19 LED bulbs and Hue Bridge, 16 million colors, works with Alexa, Google, and Apple HomeKit", "https://placehold.co/600x400/16213e/0dcaf0?text=Philips+Hue+Starter+Kit", 179.99m, "SH-PHI-HUE-SK", 3),
        new(9, "Google Nest Learning Thermostat 4th Gen", "AI-powered smart thermostat with auto-schedule learning, energy savings dashboard, remote sensor support, Matter and Google Home integration", "https://placehold.co/600x400/16213e/0dcaf0?text=Nest+Thermostat+4", 279.99m, "SH-GOOG-NEST4", 3),
        // Networking (4)
        new(10, "ASUS RT-AXE7800 Tri-Band Wi-Fi 6E Router", "Tri-band Wi-Fi 6E router with 6GHz band, AiMesh support, AiProtection Pro network security, adaptive QoS, 2.5G WAN port, and OFDMA technology", "https://placehold.co/600x400/1b2a4a/53d8fb?text=ASUS+RT-AXE7800", 299.99m, "NET-ASUS-AXE7800", 4),
        new(11, "eero Pro 6E Mesh Wi-Fi System (3-Pack)", "Tri-band mesh Wi-Fi 6E system covering up to 6000 sq ft, built-in Zigbee smart home hub, 2.5G Ethernet port, automatic updates, TrueMesh routing", "https://placehold.co/600x400/1b2a4a/53d8fb?text=eero+Pro+6E+3-Pack", 499.99m, "NET-EERO-PRO6E-3", 4),
        // Home Appliances (5)
        new(12, "iRobot Roomba j9+ Self-Emptying Robot Vacuum", "Robot vacuum with PrecisionVision navigation, 3-stage cleaning, automatic dirt disposal base, smart mapping, obstacle avoidance, and iRobot OS", "https://placehold.co/600x400/2d4059/f07b3f?text=Roomba+j9%2B", 799.99m, "HA-IRB-J9PLUS", 5),
        new(13, "Dyson Purifier Hot+Cool HP07", "HEPA air purifier, heater, and fan with whole-room purification, real-time air quality reporting, activated carbon filter, and Dyson Link app control", "https://placehold.co/600x400/2d4059/f07b3f?text=Dyson+HP07", 649.99m, "HA-DYS-HP07", 5),
        new(14, "Breville Barista Touch Impress Espresso Machine", "Automatic espresso machine with assisted tamping, intuitive touchscreen, ThermoJet heating, integrated grinder with 30 settings, and auto milk texturing", "https://placehold.co/600x400/2d4059/f07b3f?text=Breville+Barista+Touch", 1099.95m, "HA-BRV-BTI", 5),
    ];
}
