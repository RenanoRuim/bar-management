using BarManagement.Domain.Products;
using BarManagement.Domain.Orders;
using BarManagement.Domain.Finance;
using BarManagement.Domain.WorkHours;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BarManagement.Infrastructure.Persistence;

public sealed class BarManagementDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public BarManagementDbContext(DbContextOptions<BarManagementDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<InternalConsumptionReview> InternalConsumptionReviews =>
        Set<InternalConsumptionReview>();

    public DbSet<RestaurantTable> RestaurantTables => Set<RestaurantTable>();

    public DbSet<DiningOrder> DiningOrders => Set<DiningOrder>();

    public DbSet<MenuDish> MenuDishes => Set<MenuDish>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderItemAdjustment> OrderItemAdjustments => Set<OrderItemAdjustment>();

    public DbSet<Sale> Sales => Set<Sale>();

    public DbSet<DailyMenu> DailyMenus => Set<DailyMenu>();

    public DbSet<DailyMenuItem> DailyMenuItems => Set<DailyMenuItem>();

    public DbSet<FinancialCategory> FinancialCategories => Set<FinancialCategory>();

    public DbSet<FinancialEntry> FinancialEntries => Set<FinancialEntry>();

    public DbSet<FinancialEntryAdjustment> FinancialEntryAdjustments =>
        Set<FinancialEntryAdjustment>();

    public DbSet<FinancialPayment> FinancialPayments => Set<FinancialPayment>();

    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();

    public DbSet<WorkInterval> WorkIntervals => Set<WorkInterval>();

    public DbSet<WorkShiftCorrection> WorkShiftCorrections =>
        Set<WorkShiftCorrection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products", table =>
            {
                table.HasCheckConstraint(
                    "ck_products_quantity_non_negative",
                    "quantity >= 0");
                table.HasCheckConstraint(
                    "ck_products_commercial_fields_by_sector",
                    "(sector = 'Bar' AND sale_price IS NOT NULL AND sale_price > 0 AND type IS NOT NULL AND type IN ('Bebidas', 'Lanches', 'Doces')) " +
                    "OR (sector = 'Cozinha' AND sale_price IS NULL AND type IS NULL)");
                table.HasCheckConstraint(
                    "ck_products_sector_allowed",
                    "sector IN ('Bar', 'Cozinha')");
            });

            entity.HasKey(product => product.Id);
            entity.Property(product => product.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();
            entity.Property(product => product.Name)
                .HasColumnName("name")
                .IsRequired();
            entity.Property(product => product.Quantity)
                .HasColumnName("quantity")
                .IsRequired();
            entity.Property(product => product.SalePrice)
                .HasColumnName("sale_price");
            entity.Property(product => product.Type)
                .HasColumnName("type")
                .HasConversion<string>();
            entity.Property(product => product.Sector)
                .HasColumnName("sector")
                .HasConversion<string>()
                .IsRequired();
            entity.Property(product => product.ImageUrl)
                .HasColumnName("image_url")
                .HasMaxLength(500);
            entity.Property(product => product.IsActive)
                .HasColumnName("is_active")
                .HasDefaultValue(true)
                .IsRequired();
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("stock_movements", table =>
            {
                table.HasCheckConstraint(
                    "ck_stock_movements_quantity",
                    "(type = 'SaldoInicial' AND quantity >= 0 AND quantity_after = quantity) " +
                    "OR (type IN ('Entrada', 'Retirada') AND quantity > 0 AND quantity_after >= 0) " +
                    "OR (type = 'AjusteCompensatorio' AND quantity <> 0 AND quantity_after >= 0)");
                table.HasCheckConstraint(
                    "ck_stock_movements_type_allowed",
                    "type IN ('SaldoInicial', 'Entrada', 'Retirada', 'AjusteCompensatorio')");
                table.HasCheckConstraint(
                    "ck_stock_movements_exit_details",
                    "(type = 'Retirada' AND (exit_reason IS NULL OR " +
                    "exit_reason IN ('Venda', 'ConsumoInterno', 'Perda')) " +
                    "AND compensates_movement_id IS NULL) OR " +
                    "(type = 'AjusteCompensatorio' AND exit_reason IS NULL " +
                    "AND compensates_movement_id IS NOT NULL AND justification IS NOT NULL) OR " +
                    "(type IN ('SaldoInicial', 'Entrada') AND exit_reason IS NULL " +
                    "AND compensates_movement_id IS NULL AND justification IS NULL)");
            });

            entity.HasKey(movement => movement.Id);
            entity.Property(movement => movement.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();
            entity.Property(movement => movement.ProductId)
                .HasColumnName("product_id")
                .IsRequired();
            entity.Property(movement => movement.OperationId)
                .HasColumnName("operation_id")
                .IsRequired();
            entity.Property(movement => movement.Type)
                .HasColumnName("type")
                .HasConversion<string>()
                .IsRequired();
            entity.Property(movement => movement.Quantity)
                .HasColumnName("quantity")
                .IsRequired();
            entity.Property(movement => movement.QuantityAfter)
                .HasColumnName("quantity_after")
                .IsRequired();
            entity.Property(movement => movement.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();
            entity.Property(movement => movement.CreatedByUserId)
                .HasColumnName("created_by_user_id");
            entity.Property(movement => movement.ExitReason)
                .HasColumnName("exit_reason")
                .HasConversion<string?>();
            entity.Property(movement => movement.CompensatesMovementId)
                .HasColumnName("compensates_movement_id");
            entity.Property(movement => movement.Justification)
                .HasColumnName("justification");

            entity.HasIndex(movement => movement.OperationId)
                .IsUnique();
            entity.HasOne<Product>()
                .WithMany()
                .HasForeignKey(movement => movement.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(movement => movement.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<StockMovement>()
                .WithMany()
                .HasForeignKey(movement => movement.CompensatesMovementId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InternalConsumptionReview>(entity =>
        {
            entity.ToTable("internal_consumption_reviews", table =>
            {
                table.HasCheckConstraint(
                    "ck_internal_consumption_reviews_status",
                    "status IN ('Pendente', 'Aprovado', 'Rejeitado')");
                table.HasCheckConstraint(
                    "ck_internal_consumption_reviews_review_fields",
                    "(status = 'Pendente' AND reviewed_at_utc IS NULL " +
                    "AND reviewed_by_user_id IS NULL AND review_reason IS NULL) OR " +
                    "(status IN ('Aprovado', 'Rejeitado') AND reviewed_at_utc IS NOT NULL " +
                    "AND reviewed_by_user_id IS NOT NULL AND review_reason IS NOT NULL)");
            });

            entity.HasKey(review => review.Id);
            entity.Property(review => review.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();
            entity.Property(review => review.MovementId)
                .HasColumnName("movement_id")
                .IsRequired();
            entity.Property(review => review.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .IsRequired();
            entity.Property(review => review.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();
            entity.Property(review => review.ReviewedAtUtc)
                .HasColumnName("reviewed_at_utc");
            entity.Property(review => review.ReviewedByUserId)
                .HasColumnName("reviewed_by_user_id");
            entity.Property(review => review.ReviewReason)
                .HasColumnName("review_reason");

            entity.HasIndex(review => review.MovementId).IsUnique();
            entity.HasOne(review => review.Movement)
                .WithMany()
                .HasForeignKey(review => review.MovementId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(review => review.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RestaurantTable>(entity =>
        {
            entity.ToTable("restaurant_tables");
            entity.HasKey(table => table.Id);
            entity.Property(table => table.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(table => table.Name).HasColumnName("name").IsRequired();
            entity.Property(table => table.IsActive)
                .HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            entity.Property(table => table.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(table => table.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(table => table.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DiningOrder>(entity =>
        {
            entity.ToTable("dining_orders", table =>
            {
                table.HasCheckConstraint(
                    "ck_dining_orders_status",
                    "status IN ('Aberto', 'Fechado')");
                table.HasCheckConstraint(
                    "ck_dining_orders_closed_fields",
                    "(status = 'Aberto' AND closed_at_utc IS NULL AND closed_by_user_id IS NULL) OR " +
                    "(status = 'Fechado' AND closed_at_utc IS NOT NULL AND closed_by_user_id IS NOT NULL)");
            });
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(order => order.TableId).HasColumnName("table_id").IsRequired();
            entity.Property(order => order.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(order => order.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(order => order.LastChangedAtUtc)
                .HasColumnName("last_changed_at_utc").IsRequired();
            entity.Property(order => order.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.Property(order => order.ClosedAtUtc).HasColumnName("closed_at_utc");
            entity.Property(order => order.ClosedByUserId).HasColumnName("closed_by_user_id");
            entity.HasIndex(order => new { order.TableId, order.Status });
            entity.HasOne(order => order.Table)
                .WithMany(table => table.Orders)
                .HasForeignKey(order => order.TableId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(order => order.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(order => order.ClosedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MenuDish>(entity =>
        {
            entity.ToTable("menu_dishes", table =>
                table.HasCheckConstraint("ck_menu_dishes_sale_price", "sale_price > 0"));
            entity.HasKey(dish => dish.Id);
            entity.Property(dish => dish.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(dish => dish.Name).HasColumnName("name").IsRequired();
            entity.Property(dish => dish.SalePrice)
                .HasColumnName("sale_price").IsRequired();
            entity.Property(dish => dish.IsActive)
                .HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            entity.Property(dish => dish.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(dish => dish.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.Property(dish => dish.UpdatedAtUtc).HasColumnName("updated_at_utc");
            entity.Property(dish => dish.UpdatedByUserId).HasColumnName("updated_by_user_id");
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(dish => dish.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(dish => dish.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items", table =>
            {
                table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0");
                table.HasCheckConstraint("ck_order_items_unit_price", "unit_price > 0");
                table.HasCheckConstraint(
                    "ck_order_items_source",
                    "(product_id IS NOT NULL AND menu_dish_id IS NULL AND stock_movement_id IS NOT NULL) OR " +
                    "(product_id IS NULL AND menu_dish_id IS NOT NULL AND stock_movement_id IS NULL)");
            });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(item => item.OrderId).HasColumnName("order_id").IsRequired();
            entity.Property(item => item.ProductId).HasColumnName("product_id");
            entity.Property(item => item.MenuDishId).HasColumnName("menu_dish_id");
            entity.Property(item => item.StockMovementId).HasColumnName("stock_movement_id");
            entity.Property(item => item.OperationId).HasColumnName("operation_id").IsRequired();
            entity.Property(item => item.Name).HasColumnName("name").IsRequired();
            entity.Property(item => item.Quantity).HasColumnName("quantity").IsRequired();
            entity.Property(item => item.UnitPrice)
                .HasColumnName("unit_price").IsRequired();
            entity.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(item => item.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.HasIndex(item => item.OperationId).IsUnique();
            entity.HasIndex(item => item.StockMovementId).IsUnique();
            entity.HasOne<DiningOrder>()
                .WithMany(order => order.Items)
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>()
                .WithMany()
                .HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MenuDish>()
                .WithMany()
                .HasForeignKey(item => item.MenuDishId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockMovement>()
                .WithMany()
                .HasForeignKey(item => item.StockMovementId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(item => item.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderItemAdjustment>(entity =>
        {
            entity.ToTable("order_item_adjustments", table =>
                table.HasCheckConstraint("ck_order_item_adjustments_delta", "quantity_delta < 0"));
            entity.HasKey(adjustment => adjustment.Id);
            entity.Property(adjustment => adjustment.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(adjustment => adjustment.OrderItemId)
                .HasColumnName("order_item_id").IsRequired();
            entity.Property(adjustment => adjustment.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(adjustment => adjustment.QuantityDelta)
                .HasColumnName("quantity_delta").IsRequired();
            entity.Property(adjustment => adjustment.Reason)
                .HasColumnName("reason").IsRequired();
            entity.Property(adjustment => adjustment.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(adjustment => adjustment.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.HasIndex(adjustment => adjustment.OperationId).IsUnique();
            entity.HasOne<OrderItem>()
                .WithMany(item => item.Adjustments)
                .HasForeignKey(adjustment => adjustment.OrderItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(adjustment => adjustment.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.ToTable("sales", table =>
            {
                table.HasCheckConstraint("ck_sales_total", "total > 0");
                table.HasCheckConstraint(
                    "ck_sales_status",
                    "status IN ('Pendente', 'Validada', 'Devolvida')");
                table.HasCheckConstraint(
                    "ck_sales_review_fields",
                    "(status = 'Pendente' AND reviewed_at_utc IS NULL " +
                    "AND reviewed_by_user_id IS NULL AND review_reason IS NULL) OR " +
                    "(status IN ('Validada', 'Devolvida') AND reviewed_at_utc IS NOT NULL " +
                    "AND reviewed_by_user_id IS NOT NULL AND review_reason IS NOT NULL)");
            });
            entity.HasKey(sale => sale.Id);
            entity.Property(sale => sale.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(sale => sale.OrderId).HasColumnName("order_id").IsRequired();
            entity.Property(sale => sale.Total)
                .HasColumnName("total").IsRequired();
            entity.Property(sale => sale.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(sale => sale.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(sale => sale.ClosedByUserId)
                .HasColumnName("closed_by_user_id").IsRequired();
            entity.Property(sale => sale.ReviewedAtUtc).HasColumnName("reviewed_at_utc");
            entity.Property(sale => sale.ReviewedByUserId).HasColumnName("reviewed_by_user_id");
            entity.Property(sale => sale.ReviewReason).HasColumnName("review_reason");
            entity.HasIndex(sale => sale.Status);
            entity.HasOne(sale => sale.Order)
                .WithMany(order => order.Sales)
                .HasForeignKey(sale => sale.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(sale => sale.ClosedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(sale => sale.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DailyMenu>(entity =>
        {
            entity.ToTable("daily_menus", table =>
                table.HasCheckConstraint(
                    "ck_daily_menus_status",
                    "status IN ('Rascunho', 'Publicado')"));
            entity.HasKey(menu => menu.Id);
            entity.Property(menu => menu.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(menu => menu.MenuDate)
                .HasColumnName("menu_date").IsRequired();
            entity.Property(menu => menu.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(menu => menu.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(menu => menu.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.Property(menu => menu.PublishedAtUtc)
                .HasColumnName("published_at_utc");
            entity.Property(menu => menu.PublishedByUserId)
                .HasColumnName("published_by_user_id");
            entity.HasIndex(menu => menu.MenuDate).IsUnique();
            entity.HasMany(menu => menu.Items)
                .WithOne()
                .HasForeignKey(item => item.DailyMenuId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(menu => menu.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(menu => menu.PublishedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DailyMenuItem>(entity =>
        {
            entity.ToTable("daily_menu_items", table =>
            {
                table.HasCheckConstraint(
                    "ck_daily_menu_items_price",
                    "price > 0");
                table.HasCheckConstraint(
                    "ck_daily_menu_items_order",
                    "display_order >= 0");
            });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(item => item.DailyMenuId)
                .HasColumnName("daily_menu_id").IsRequired();
            entity.Property(item => item.DishId)
                .HasColumnName("dish_id").IsRequired();
            entity.Property(item => item.DishName)
                .HasColumnName("dish_name").IsRequired();
            entity.Property(item => item.Price)
                .HasColumnName("price").HasPrecision(12, 2).IsRequired();
            entity.Property(item => item.DisplayOrder)
                .HasColumnName("display_order").IsRequired();
            entity.Property(item => item.IsAvailable)
                .HasColumnName("is_available").IsRequired();
            entity.HasIndex(item => new { item.DailyMenuId, item.DishId }).IsUnique();
            entity.HasIndex(item => new { item.DailyMenuId, item.DisplayOrder });
            entity.HasOne<MenuDish>()
                .WithMany()
                .HasForeignKey(item => item.DishId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialCategory>(entity =>
        {
            entity.ToTable("financial_categories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(category => category.Name)
                .HasColumnName("name").IsRequired();
            entity.Property(category => category.Kind)
                .HasColumnName("kind").HasConversion<string>().IsRequired();
            entity.Property(category => category.IsActive)
                .HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            entity.HasIndex(category => new { category.Kind, category.Name }).IsUnique();

            var revenue = new
            {
                Id = new Guid("10000000-0000-0000-0000-000000000001"),
                Name = "Vendas",
                Kind = FinancialCategoryKind.Receita,
                IsActive = true
            };
            var otherRevenue = new
            {
                Id = new Guid("10000000-0000-0000-0000-000000000002"),
                Name = "Outras receitas",
                Kind = FinancialCategoryKind.Receita,
                IsActive = true
            };
            var operations = new
            {
                Id = new Guid("20000000-0000-0000-0000-000000000001"),
                Name = "Operacionais",
                Kind = FinancialCategoryKind.Despesa,
                IsActive = true
            };
            var administrative = new
            {
                Id = new Guid("20000000-0000-0000-0000-000000000002"),
                Name = "Administrativas",
                Kind = FinancialCategoryKind.Despesa,
                IsActive = true
            };
            entity.HasData(revenue, otherRevenue, operations, administrative);
        });

        modelBuilder.Entity<FinancialEntry>(entity =>
        {
            entity.ToTable("financial_entries", table =>
            {
                table.HasCheckConstraint(
                    "ck_financial_entries_amount",
                    "amount > 0");
                table.HasCheckConstraint(
                    "ck_financial_entries_kind",
                    "kind IN ('Receber', 'Pagar')");
                table.HasCheckConstraint(
                    "ck_financial_entries_status",
                    "status IN ('Pendente', 'Parcial', 'Pago', 'Vencido', 'Cancelado')");
                table.HasCheckConstraint(
                    "ck_financial_entries_cancelled_fields",
                    "(status <> 'Cancelado' AND cancelled_at_utc IS NULL " +
                    "AND cancelled_by_user_id IS NULL AND cancellation_reason IS NULL) OR " +
                    "(status = 'Cancelado' AND cancelled_at_utc IS NOT NULL " +
                    "AND cancelled_by_user_id IS NOT NULL AND cancellation_reason IS NOT NULL)");
                table.HasCheckConstraint(
                    "ck_financial_entries_receivable_sale",
                    "(kind = 'Pagar' AND sale_id IS NULL) OR " +
                    "(kind = 'Receber' AND sale_id IS NOT NULL)");
            });
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(entry => entry.Kind)
                .HasColumnName("kind").HasConversion<string>().IsRequired();
            entity.Property(entry => entry.CategoryId)
                .HasColumnName("category_id").IsRequired();
            entity.Property(entry => entry.Description)
                .HasColumnName("description").IsRequired();
            entity.Property(entry => entry.Amount)
                .HasColumnName("amount").HasPrecision(12, 2).IsRequired();
            entity.Property(entry => entry.CompetenceDateUtc)
                .HasColumnName("competence_date_utc").IsRequired();
            entity.Property(entry => entry.DueDateUtc)
                .HasColumnName("due_date_utc").IsRequired();
            entity.Property(entry => entry.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(entry => entry.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(entry => entry.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.Property(entry => entry.UpdatedAtUtc)
                .HasColumnName("updated_at_utc");
            entity.Property(entry => entry.UpdatedByUserId)
                .HasColumnName("updated_by_user_id");
            entity.Property(entry => entry.CancelledAtUtc)
                .HasColumnName("cancelled_at_utc");
            entity.Property(entry => entry.CancelledByUserId)
                .HasColumnName("cancelled_by_user_id");
            entity.Property(entry => entry.CancellationReason)
                .HasColumnName("cancellation_reason");
            entity.Property(entry => entry.Supplier)
                .HasColumnName("supplier");
            entity.Property(entry => entry.SaleId)
                .HasColumnName("sale_id");
            entity.HasIndex(entry => entry.Status);
            entity.HasIndex(entry => entry.SaleId).IsUnique();
            entity.HasOne(entry => entry.Category)
                .WithMany()
                .HasForeignKey(entry => entry.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Sale>()
                .WithMany()
                .HasForeignKey(entry => entry.SaleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entry => entry.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entry => entry.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entry => entry.CancelledByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialEntryAdjustment>(entity =>
        {
            entity.ToTable("financial_entry_adjustments", table =>
                table.HasCheckConstraint(
                    "ck_financial_entry_adjustments_delta",
                    "amount_delta <> 0"));
            entity.HasKey(adjustment => adjustment.Id);
            entity.Property(adjustment => adjustment.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(adjustment => adjustment.EntryId)
                .HasColumnName("entry_id").IsRequired();
            entity.Property(adjustment => adjustment.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(adjustment => adjustment.AmountDelta)
                .HasColumnName("amount_delta").HasPrecision(12, 2).IsRequired();
            entity.Property(adjustment => adjustment.Reason)
                .HasColumnName("reason").IsRequired();
            entity.Property(adjustment => adjustment.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(adjustment => adjustment.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.HasIndex(adjustment => adjustment.OperationId).IsUnique();
            entity.HasOne<FinancialEntry>()
                .WithMany(entry => entry.Adjustments)
                .HasForeignKey(adjustment => adjustment.EntryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(adjustment => adjustment.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialPayment>(entity =>
        {
            entity.ToTable("financial_payments", table =>
            {
                table.HasCheckConstraint(
                    "ck_financial_payments_amount",
                    "amount > 0");
                table.HasCheckConstraint(
                    "ck_financial_payments_status",
                    "status IN ('Confirmado', 'Estornado')");
                table.HasCheckConstraint(
                    "ck_financial_payments_method",
                    "method IN ('Dinheiro', 'PIX', 'CartaoDebito', 'CartaoCredito')");
                table.HasCheckConstraint(
                    "ck_financial_payments_estorno_fields",
                    "(status = 'Confirmado' AND estornado_at_utc IS NULL " +
                    "AND estornado_by_user_id IS NULL AND estorno_reason IS NULL " +
                    "AND estorno_operation_id IS NULL) OR " +
                    "(status = 'Estornado' AND estornado_at_utc IS NOT NULL " +
                    "AND estornado_by_user_id IS NOT NULL AND estorno_reason IS NOT NULL " +
                    "AND estorno_operation_id IS NOT NULL)");
            });
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(payment => payment.EntryId)
                .HasColumnName("entry_id").IsRequired();
            entity.Property(payment => payment.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(payment => payment.Amount)
                .HasColumnName("amount").HasPrecision(12, 2).IsRequired();
            entity.Property(payment => payment.Method)
                .HasColumnName("method").HasConversion<string>().IsRequired();
            entity.Property(payment => payment.PaidAtUtc)
                .HasColumnName("paid_at_utc").IsRequired();
            entity.Property(payment => payment.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(payment => payment.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.Property(payment => payment.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(payment => payment.EstornadoAtUtc)
                .HasColumnName("estornado_at_utc");
            entity.Property(payment => payment.EstornadoByUserId)
                .HasColumnName("estornado_by_user_id");
            entity.Property(payment => payment.EstornoReason)
                .HasColumnName("estorno_reason");
            entity.Property(payment => payment.EstornoOperationId)
                .HasColumnName("estorno_operation_id");
            entity.Property(payment => payment.Note)
                .HasColumnName("note");
            entity.HasIndex(payment => payment.OperationId).IsUnique();
            entity.HasIndex(payment => payment.EstornoOperationId).IsUnique();
            entity.HasIndex(payment => payment.EntryId);
            entity.HasOne<FinancialEntry>()
                .WithMany(entry => entry.Payments)
                .HasForeignKey(payment => payment.EntryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(payment => payment.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(payment => payment.EstornadoByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WorkShift>(entity =>
        {
            entity.ToTable("work_shifts", table =>
            {
                table.HasCheckConstraint(
                    "ck_work_shifts_status",
                    "status IN ('Aberto', 'Fechado', 'Corrigido')");
                table.HasCheckConstraint(
                    "ck_work_shifts_closed_fields",
                    "(status = 'Aberto' AND ended_at_utc IS NULL) OR " +
                    "(status IN ('Fechado', 'Corrigido') AND ended_at_utc IS NOT NULL)");
            });
            entity.HasKey(shift => shift.Id);
            entity.Property(shift => shift.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(shift => shift.EmployeeUserId)
                .HasColumnName("employee_user_id").IsRequired();
            entity.Property(shift => shift.StartedAtUtc)
                .HasColumnName("started_at_utc").IsRequired();
            entity.Property(shift => shift.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(shift => shift.EndedAtUtc)
                .HasColumnName("ended_at_utc");
            entity.Property(shift => shift.EndOperationId)
                .HasColumnName("end_operation_id");
            entity.Property(shift => shift.Status)
                .HasColumnName("status").HasConversion<string>().IsRequired();
            entity.Property(shift => shift.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.Property(shift => shift.CreatedByUserId)
                .HasColumnName("created_by_user_id").IsRequired();
            entity.HasIndex(shift => new { shift.EmployeeUserId, shift.StartedAtUtc });
            entity.HasIndex(shift => new { shift.EmployeeUserId, shift.Status });
            entity.HasIndex(shift => shift.OperationId).IsUnique();
            entity.HasIndex(shift => shift.EndOperationId).IsUnique();
            entity.HasMany(shift => shift.Intervals)
                .WithOne()
                .HasForeignKey(interval => interval.ShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(shift => shift.Corrections)
                .WithOne()
                .HasForeignKey(correction => correction.ShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(shift => shift.EmployeeUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(shift => shift.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WorkInterval>(entity =>
        {
            entity.ToTable("work_intervals", table =>
            {
                table.HasCheckConstraint(
                    "ck_work_intervals_started",
                    "started_at_utc IS NOT NULL");
                table.HasCheckConstraint(
                    "ck_work_intervals_order",
                    "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
            });
            entity.HasKey(interval => interval.Id);
            entity.Property(interval => interval.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(interval => interval.ShiftId)
                .HasColumnName("shift_id").IsRequired();
            entity.Property(interval => interval.StartedAtUtc)
                .HasColumnName("started_at_utc").IsRequired();
            entity.Property(interval => interval.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(interval => interval.EndedAtUtc)
                .HasColumnName("ended_at_utc");
            entity.Property(interval => interval.EndOperationId)
                .HasColumnName("end_operation_id");
            entity.HasIndex(interval => new { interval.ShiftId, interval.StartedAtUtc });
            entity.HasIndex(interval => interval.OperationId).IsUnique();
            entity.HasIndex(interval => interval.EndOperationId).IsUnique();
        });

        modelBuilder.Entity<WorkShiftCorrection>(entity =>
        {
            entity.ToTable("work_shift_corrections");
            entity.HasKey(correction => correction.Id);
            entity.Property(correction => correction.Id)
                .HasColumnName("id").ValueGeneratedNever();
            entity.Property(correction => correction.ShiftId)
                .HasColumnName("shift_id").IsRequired();
            entity.Property(correction => correction.IntervalId)
                .HasColumnName("interval_id");
            entity.Property(correction => correction.FieldName)
                .HasColumnName("field_name").IsRequired();
            entity.Property(correction => correction.PreviousValue)
                .HasColumnName("previous_value");
            entity.Property(correction => correction.NewValue)
                .HasColumnName("new_value");
            entity.Property(correction => correction.CorrectedByUserId)
                .HasColumnName("corrected_by_user_id").IsRequired();
            entity.Property(correction => correction.Reason)
                .HasColumnName("reason").IsRequired();
            entity.Property(correction => correction.OperationId)
                .HasColumnName("operation_id").IsRequired();
            entity.Property(correction => correction.CreatedAtUtc)
                .HasColumnName("created_at_utc").IsRequired();
            entity.HasIndex(correction => correction.OperationId).IsUnique();
            entity.HasIndex(correction => correction.IntervalId);
            entity.HasOne<WorkInterval>()
                .WithMany()
                .HasForeignKey(correction => correction.IntervalId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(correction => correction.CorrectedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
