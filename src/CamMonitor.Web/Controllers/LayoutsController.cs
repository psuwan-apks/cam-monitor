using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CamMonitor.Core.Data;
using CamMonitor.Core.Models;

namespace CamMonitor.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LayoutsController : ControllerBase
    {
        private readonly CamDbContext _db;

        public LayoutsController(CamDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ViewLayout>>> GetLayouts()
        {
            return await _db.ViewLayouts.AsNoTracking().ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ViewLayout>> GetLayout(string id)
        {
            var layout = await _db.ViewLayouts.FindAsync(id);
            if (layout == null) return NotFound();
            return layout;
        }

        [HttpPost]
        public async Task<ActionResult<ViewLayout>> CreateLayout(ViewLayout layout)
        {
            if (string.IsNullOrEmpty(layout.Id)) layout.Id = System.Guid.NewGuid().ToString();

            if (layout.IsDefault)
            {
                var currentDefaults = await _db.ViewLayouts.Where(l => l.IsDefault).ToListAsync();
                foreach (var d in currentDefaults) d.IsDefault = false;
            }

            _db.ViewLayouts.Add(layout);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetLayout), new { id = layout.Id }, layout);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateLayout(string id, ViewLayout layout)
        {
            if (id != layout.Id) return BadRequest();

            if (layout.IsDefault)
            {
                var existingDefaults = await _db.ViewLayouts.Where(l => l.IsDefault && l.Id != id).ToListAsync();
                foreach (var d in existingDefaults) d.IsDefault = false;
            }

            _db.Entry(layout).State = EntityState.Modified;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteLayout(string id)
        {
            var layout = await _db.ViewLayouts.FindAsync(id);
            if (layout == null) return NotFound();

            _db.ViewLayouts.Remove(layout);
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
