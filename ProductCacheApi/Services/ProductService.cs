using ProductCacheApi.Models;

namespace ProductCacheApi.Services;

// Model


// Interface for testability
public interface IProductService
{
    Task<List<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(int id);
    Task<Product> CreateAsync(Product product);
    Task<Product?> DeleteAsync(int id);
    
}

// In-memory implementation (replace with DB in production)
public class ProductService : IProductService
{
    private readonly List<Product> _products = new()
    {
        new(1, "Laptop Pro", 1299.99m, "Electronics"),
        new(2, "Wireless Mouse", 49.99m, "Accessories"),
        new(3, "USB-C Hub", 79.99m, "Accessories"),
        new(4, "Mechanical Keyboard", 119.99m, "Accessories"),
        new(5, "Noise-Cancelling Headphones", 199.99m, "Electronics"),
        new(6, "Smartphone X", 999.99m, "Electronics"),
        new(7, "Portable SSD 1TB", 149.99m, "Storage"),
        new(8, "Gaming Chair", 299.99m, "Furniture"),
        new(9, "4K Monitor", 399.99m, "Electronics"),
        new(10, "Bluetooth Speaker", 89.99m, "Electronics"),
        new(11, "Smartwatch Series 5", 249.99m, "Wearables"),
        new(12, "Drone Camera", 599.99m, "Electronics"),
        new(13, "Wireless Charger", 39.99m, "Accessories"),
        new(14, "VR Headset", 349.99m, "Electronics"),
        new(15, "External Hard Drive 2TB", 99.99m, "Storage"),
        new(16, "Fitness Tracker", 129.99m, "Wearables"),
        new(17, "Smart Home Hub", 149.99m, "Electronics"),
        new(18, "Electric Standing Desk", 499.99m, "Furniture"),
        new(19, "HD Webcam", 79.99m, "Accessories"),
        new(20, "Laser Printer", 229.99m, "Electronics"),

    };

    public Task<List<Product>> GetAllAsync() =>
        Task.FromResult(_products);

    public Task<Product?> GetByIdAsync(int id) =>
        Task.FromResult(_products.FirstOrDefault(p => p.Id == id));

    public Task<Product> CreateAsync(Product product)
    {
        var newProduct = product with { Id = _products.Max(p => p.Id) + 1 };
        _products.Add(newProduct);
        return Task.FromResult(newProduct);
    }


    public Task<Product?> DeleteAsync(int id)
    {
        var delProduct = _products.FirstOrDefault(p => p.Id == id);
        if (delProduct != null)
        {
            _products.Remove(delProduct);
            return Task.FromResult(delProduct);
        }
        return Task.FromResult<Product?>(null);
    }


   


}