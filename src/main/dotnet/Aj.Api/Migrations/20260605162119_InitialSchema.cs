using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Aj.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "category_seq");

            migrationBuilder.CreateSequence(
                name: "plugin_object_seq");

            migrationBuilder.CreateSequence(
                name: "product_seq");

            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('category_seq')"),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "plugins",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    manifest = table.Column<Dictionary<string, object>>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugins", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('product_seq')"),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    photo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    price = table.Column<decimal>(type: "numeric(19,2)", nullable: false),
                    sku = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    category_id = table.Column<long>(type: "bigint", nullable: false),
                    plugin_data = table.Column<Dictionary<string, object>>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_products", x => x.id);
                    table.ForeignKey(
                        name: "fk_products_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plugin_objects",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('plugin_object_seq')"),
                    plugin_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    object_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    object_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    data = table.Column<Dictionary<string, object>>(type: "jsonb", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    entity_id = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_objects", x => x.id);
                    table.ForeignKey(
                        name: "fk_plugin_objects_plugin_id",
                        column: x => x.plugin_id,
                        principalTable: "plugins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "categories",
                columns: new[] { "id", "created_at", "description", "name", "updated_at" },
                values: new object[,]
                {
                    { 1L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Smart TVs, OLED, QLED, and LED displays for home entertainment", "Televisions", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 2L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Soundbars, speakers, and home theater audio equipment", "Audio Systems", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 3L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Smart assistants, hubs, sensors, and connected home devices", "Smart Home", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 4L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Routers, mesh systems, range extenders, and network switches", "Networking", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 5L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Robot vacuums, air purifiers, and smart kitchen appliances", "Home Appliances", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) }
                });

            migrationBuilder.InsertData(
                table: "products",
                columns: new[] { "id", "category_id", "created_at", "description", "name", "photo_url", "plugin_data", "price", "sku", "updated_at" },
                values: new object[,]
                {
                    { 1L, 1L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Self-lit OLED pixels with α9 Gen7 AI Processor, Dolby Vision and Dolby Atmos, webOS 24, 120Hz refresh rate with NVIDIA G-SYNC and AMD FreeSync support", "LG C4 65\" OLED evo 4K Smart TV", "https://placehold.co/600x400/1a1a2e/e94560?text=LG+C4+65+OLED", null, 1799.99m, "TV-LG-C4-65", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 2L, 1L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "OLED HDR+ with NQ4 AI Gen2 Processor, Motion Xcelerator 144Hz, Object Tracking Sound Lite, built-in Samsung Gaming Hub and SmartThings", "Samsung 55\" S90D OLED 4K Smart TV", "https://placehold.co/600x400/1a1a2e/e94560?text=Samsung+S90D+55+OLED", null, 1299.99m, "TV-SAM-S90D-55", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 3L, 1L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "XR Processor with XR Backlight Master Drive, Mini LED with local dimming, Google TV, BRAVIA XR TRILUMINOS PRO display, HDMI 2.1 with 4K/120fps", "Sony Bravia 7 75\" Mini LED 4K Smart TV", "https://placehold.co/600x400/1a1a2e/e94560?text=Sony+Bravia+7+75", null, 2199.99m, "TV-SNY-BR7-75", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 4L, 2L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Premium smart soundbar with Dolby Atmos, 11 high-performance drivers including upward-firing speakers, Trueplay tuning, Apple AirPlay 2 and voice control", "Sonos Arc Soundbar", "https://placehold.co/600x400/0f3460/e94560?text=Sonos+Arc", null, 899.00m, "AUD-SNS-ARC", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 5L, 2L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Sleek soundbar with built-in voice assistants, ADAPTiQ audio calibration, Bose SimpleSync, Wi-Fi and Bluetooth, HDMI eARC connectivity", "Bose Smart Soundbar 700", "https://placehold.co/600x400/0f3460/e94560?text=Bose+Soundbar+700", null, 799.00m, "AUD-BOSE-SB700", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 6L, 2L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Hi-Fi active bookshelf speakers with Uni-Q driver array, built-in DAC and amplification, Wi-Fi, Bluetooth, HDMI, MQA decoding, and Roon Ready", "KEF LS50 Wireless II Bookshelf Speakers", "https://placehold.co/600x400/0f3460/e94560?text=KEF+LS50+Wireless+II", null, 2499.99m, "AUD-KEF-LS50W2", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 7L, 3L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Wall-mountable 8-inch touchscreen for smart home control, built-in Zigbee and Matter hub, Alexa voice assistant, customizable dashboard with widgets", "Amazon Echo Hub 8\" Smart Home Control Panel", "https://placehold.co/600x400/16213e/0dcaf0?text=Echo+Hub+8", null, 179.99m, "SH-AMZ-ECHOHUB", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 8L, 3L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Smart lighting starter kit with 4 color-capable A19 LED bulbs and Hue Bridge, 16 million colors, works with Alexa, Google, and Apple HomeKit", "Philips Hue Starter Kit E26", "https://placehold.co/600x400/16213e/0dcaf0?text=Philips+Hue+Starter+Kit", null, 179.99m, "SH-PHI-HUE-SK", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 9L, 3L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "AI-powered smart thermostat with auto-schedule learning, energy savings dashboard, remote sensor support, Matter and Google Home integration", "Google Nest Learning Thermostat 4th Gen", "https://placehold.co/600x400/16213e/0dcaf0?text=Nest+Thermostat+4", null, 279.99m, "SH-GOOG-NEST4", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 10L, 4L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Tri-band Wi-Fi 6E router with 6GHz band, AiMesh support, AiProtection Pro network security, adaptive QoS, 2.5G WAN port, and OFDMA technology", "ASUS RT-AXE7800 Tri-Band Wi-Fi 6E Router", "https://placehold.co/600x400/1b2a4a/53d8fb?text=ASUS+RT-AXE7800", null, 299.99m, "NET-ASUS-AXE7800", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 11L, 4L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Tri-band mesh Wi-Fi 6E system covering up to 6000 sq ft, built-in Zigbee smart home hub, 2.5G Ethernet port, automatic updates, TrueMesh routing", "eero Pro 6E Mesh Wi-Fi System (3-Pack)", "https://placehold.co/600x400/1b2a4a/53d8fb?text=eero+Pro+6E+3-Pack", null, 499.99m, "NET-EERO-PRO6E-3", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 12L, 5L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Robot vacuum with PrecisionVision navigation, 3-stage cleaning, automatic dirt disposal base, smart mapping, obstacle avoidance, and iRobot OS", "iRobot Roomba j9+ Self-Emptying Robot Vacuum", "https://placehold.co/600x400/2d4059/f07b3f?text=Roomba+j9%2B", null, 799.99m, "HA-IRB-J9PLUS", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 13L, 5L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "HEPA air purifier, heater, and fan with whole-room purification, real-time air quality reporting, activated carbon filter, and Dyson Link app control", "Dyson Purifier Hot+Cool HP07", "https://placehold.co/600x400/2d4059/f07b3f?text=Dyson+HP07", null, 649.99m, "HA-DYS-HP07", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                    { 14L, 5L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "Automatic espresso machine with assisted tamping, intuitive touchscreen, ThermoJet heating, integrated grinder with 30 settings, and auto milk texturing", "Breville Barista Touch Impress Espresso Machine", "https://placehold.co/600x400/2d4059/f07b3f?text=Breville+Barista+Touch", null, 1099.95m, "HA-BRV-BTI", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) }
                });

            migrationBuilder.CreateIndex(
                name: "uk_categories_name",
                table: "categories",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_plugin_objects_entity_binding",
                table: "plugin_objects",
                columns: new[] { "plugin_id", "object_type", "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "idx_plugin_objects_entity_cross_type",
                table: "plugin_objects",
                columns: new[] { "plugin_id", "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "idx_plugin_objects_plugin_id",
                table: "plugin_objects",
                column: "plugin_id");

            migrationBuilder.CreateIndex(
                name: "idx_plugin_objects_plugin_type",
                table: "plugin_objects",
                columns: new[] { "plugin_id", "object_type" });

            migrationBuilder.CreateIndex(
                name: "uk_plugin_objects_plugin_type_id",
                table: "plugin_objects",
                columns: new[] { "plugin_id", "object_type", "object_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_products_category_id",
                table: "products",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "uk_products_sku",
                table: "products",
                column: "sku",
                unique: true);

            // GIN na plugin_data (filtry JSONB) — odpowiednik Liquibase 005.
            // EF nie generuje indeksów GIN, dodajemy surowym SQL.
            migrationBuilder.Sql(
                "CREATE INDEX idx_products_plugin_data_gin ON products USING gin (plugin_data)");

            // Synchronizacja sekwencji z seedem (HasData wstawia jawne id, nie rusza sekwencji).
            // Bez tego pierwszy INSERT przez aplikację kolidowałby z id seedu (PK violation).
            migrationBuilder.Sql(
                "SELECT setval('category_seq', (SELECT MAX(id) FROM categories))");
            migrationBuilder.Sql(
                "SELECT setval('product_seq', (SELECT MAX(id) FROM products))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS idx_products_plugin_data_gin");

            migrationBuilder.DropTable(
                name: "plugin_objects");

            migrationBuilder.DropTable(
                name: "products");

            migrationBuilder.DropTable(
                name: "plugins");

            migrationBuilder.DropTable(
                name: "categories");

            migrationBuilder.DropSequence(
                name: "category_seq");

            migrationBuilder.DropSequence(
                name: "plugin_object_seq");

            migrationBuilder.DropSequence(
                name: "product_seq");
        }
    }
}
