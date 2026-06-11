using Aj.Api.Categories;
using Aj.Api.Core.Plugin;
using Aj.Api.Products;
using Aj.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Data;

/// <summary>
/// DbContext mapujący encje na schemat zgodny z Liquibase (backend Java).
/// Sekwencje z allocationSize=1 (Java) → sekwencje increment 1 w EF, by ID się zgadzały.
/// updated_at to concurrency token + audyt (odpowiednik JPA @Version) — ustawiany w SaveChanges.
/// </summary>
public sealed class AjDbContext(DbContextOptions<AjDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PluginDescriptor> Plugins => Set<PluginDescriptor>();
    public DbSet<PluginObject> PluginObjects => Set<PluginObject>();
    public DbSet<User> Users => Set<User>();

    // Typ dla kolumn czasowych — zgodny z Liquibase/Java (LocalDateTime → bez strefy).
    // Npgsql domyślnie mapowałby DateTime na timestamptz; wymuszamy zgodność kontraktu.
    private const string Timestamp = "timestamp without time zone";

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ── sekwencje (start 1, increment 1) ──
        b.HasSequence<long>("category_seq").StartsAt(1).IncrementsBy(1);
        b.HasSequence<long>("product_seq").StartsAt(1).IncrementsBy(1);
        b.HasSequence<long>("plugin_object_seq").StartsAt(1).IncrementsBy(1);
        b.HasSequence<long>("user_seq").StartsAt(1).IncrementsBy(1);

        // ── categories ──
        b.Entity<Category>(e =>
        {
            e.ToTable("categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("nextval('category_seq')");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType(Timestamp).IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType(Timestamp).IsRequired().IsConcurrencyToken();
            e.HasIndex(x => x.Name).IsUnique().HasDatabaseName("uk_categories_name");
        });

        // ── products ──
        b.Entity<Product>(e =>
        {
            e.ToTable("products");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("nextval('product_seq')");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(2000);
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
            e.Property(x => x.Price).HasColumnName("price").HasColumnType("decimal(19,2)").IsRequired();
            e.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(50).IsRequired();
            e.Property(x => x.CategoryId).HasColumnName("category_id").IsRequired();
            e.Property(x => x.PluginData).HasColumnName("plugin_data").HasColumnType("jsonb");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType(Timestamp).IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType(Timestamp).IsRequired().IsConcurrencyToken();

            e.HasIndex(x => x.Sku).IsUnique().HasDatabaseName("uk_products_sku");
            e.HasOne(x => x.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(x => x.CategoryId)
                .HasConstraintName("fk_products_category_id")
                .OnDelete(DeleteBehavior.Restrict); // brak ON DELETE CASCADE — 409 obsłuży serwis
            e.HasIndex(x => x.CategoryId).HasDatabaseName("idx_products_category_id");
            // GIN na plugin_data (filtry JSONB) — dodany surowym SQL w migracji.
        });

        // ── plugins ── (PK string, bez sekwencji)
        b.Entity<PluginDescriptor>(e =>
        {
            e.ToTable("plugins");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasMaxLength(255).ValueGeneratedNever();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            e.Property(x => x.Version).HasColumnName("version").HasMaxLength(50);
            e.Property(x => x.Url).HasColumnName("url").HasMaxLength(500);
            e.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
            e.Property(x => x.Enabled).HasColumnName("enabled").HasDefaultValue(true).IsRequired();
            e.Property(x => x.Manifest).HasColumnName("manifest").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType(Timestamp).IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType(Timestamp).IsRequired().IsConcurrencyToken();
        });

        // ── plugin_objects ──
        b.Entity<PluginObject>(e =>
        {
            e.ToTable("plugin_objects");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("nextval('plugin_object_seq')");
            e.Property(x => x.PluginId).HasColumnName("plugin_id").HasMaxLength(255).IsRequired();
            e.Property(x => x.ObjectType).HasColumnName("object_type").HasMaxLength(255).IsRequired();
            e.Property(x => x.ObjectId).HasColumnName("object_id").HasMaxLength(255).IsRequired();
            e.Property(x => x.Data).HasColumnName("data").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(50)
                .HasConversion<string>(); // enum jako string (EnumType.STRING w Javie)
            e.Property(x => x.EntityId).HasColumnName("entity_id");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType(Timestamp).IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType(Timestamp).IsRequired().IsConcurrencyToken();

            e.HasIndex(x => new { x.PluginId, x.ObjectType, x.ObjectId })
                .IsUnique().HasDatabaseName("uk_plugin_objects_plugin_type_id");
            e.HasOne<PluginDescriptor>()
                .WithMany()
                .HasForeignKey(x => x.PluginId)
                .HasConstraintName("fk_plugin_objects_plugin_id")
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PluginId).HasDatabaseName("idx_plugin_objects_plugin_id");
            e.HasIndex(x => new { x.PluginId, x.ObjectType }).HasDatabaseName("idx_plugin_objects_plugin_type");
            e.HasIndex(x => new { x.PluginId, x.ObjectType, x.EntityType, x.EntityId })
                .HasDatabaseName("idx_plugin_objects_entity_binding");
            e.HasIndex(x => new { x.PluginId, x.EntityType, x.EntityId })
                .HasDatabaseName("idx_plugin_objects_entity_cross_type");
        });

        // ── users ── (auth — odpowiednik Liquibase 008)
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("nextval('user_seq')");
            e.Property(x => x.Username).HasColumnName("username").HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(72).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType(Timestamp).IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType(Timestamp).IsRequired().IsConcurrencyToken();
            e.HasIndex(x => x.Username).IsUnique().HasDatabaseName("uk_users_username");

            // user_permissions: kolekcja wartości w osobnej tabeli (@ElementCollection w Javie).
            // PK złożony (user_id, permission), FK CASCADE, enum jako string (VARCHAR(30)).
            e.OwnsMany(x => x.Permissions, p =>
            {
                p.ToTable("user_permissions");
                p.WithOwner().HasForeignKey("user_id").HasConstraintName("fk_user_permissions_user_id");
                p.Property(x => x.Permission).HasColumnName("permission").HasMaxLength(30)
                    .HasConversion<string>().IsRequired();
                p.HasKey("user_id", nameof(UserPermission.Permission));
            });
        });

        SeedSampleData(b);
    }

    /// <summary>Seed danych przykładowych (odpowiednik Liquibase 003) przez HasData.</summary>
    private static void SeedSampleData(ModelBuilder b)
    {
        b.Entity<Category>().HasData(SeedData.Categories.Select(c => new Category
        {
            Id = c.Id, Name = c.Name, Description = c.Description,
            CreatedAt = SeedData.SeedTime, UpdatedAt = SeedData.SeedTime
        }));

        b.Entity<Product>().HasData(SeedData.Products.Select(p => new Product
        {
            Id = p.Id, Name = p.Name, Description = p.Description, PhotoUrl = p.PhotoUrl,
            Price = p.Price, Sku = p.Sku, CategoryId = p.CategoryId,
            CreatedAt = SeedData.SeedTime, UpdatedAt = SeedData.SeedTime
        }));

        // Userzy (= Liquibase 008-seed-users). Hashe BCrypt skopiowane z Javy.
        b.Entity<User>().HasData(SeedData.Users.Select(u => new
        {
            u.Id, u.Username, u.PasswordHash,
            CreatedAt = SeedData.SeedTime, UpdatedAt = SeedData.SeedTime
        }));
        // Permissions (owned collection) — seed przez shadow FK user_id + wartość enum.
        b.Entity<User>().OwnsMany(x => x.Permissions).HasData(
            SeedData.Users.SelectMany(u => u.Permissions.Select(perm => new
            {
                user_id = u.Id,
                Permission = perm
            })));
    }
}
