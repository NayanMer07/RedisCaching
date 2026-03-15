using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ProductCacheApi.Models;
using ProductCacheApi.Services;

namespace ProductCacheApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {

        private readonly ICacheService _cache;
        private readonly IProductService _products;
        private static readonly TimeSpan _ttl = TimeSpan.FromMinutes(30);

        public ProductsController(ICacheService cache, IProductService products)
        => (_cache, _products) = (cache, products);

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var data = await _cache.GetOrSetAsync(
                key: "products:all",
                factory: () => _products.GetAllAsync(),  // DB call on miss
                ttl: _ttl);
            return Ok(new { source = "cache_or_db", data });
        }


        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var key = $"products:{id}";
            var item = await _cache.GetOrSetAsync(key,
                () => _products.GetByIdAsync(id), _ttl);
            return item is null ? NotFound() : Ok(item);
        }


        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Product p)
        {
            var created = await _products.CreateAsync(p);
            await _cache.RemoveAsync("products:all"); // invalidate stale list
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _products.DeleteAsync(id);
            await _cache.RemoveAsync($"products:{id}");
            await _cache.RemoveAsync("products:all");
            return NoContent();
        }

       
    }
}
