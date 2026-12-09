using BarManagement.Domain.Products;
using BarManagement.Domain.Orders;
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
                    "(sector = 'Bar' AND sale_price > 0 AND type IN ('Bebidas', 'Lanches', 'Doces')) " +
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
    }
}
