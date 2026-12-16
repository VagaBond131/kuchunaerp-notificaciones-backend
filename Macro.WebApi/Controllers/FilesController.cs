using Macro.Service.Interface;
using Microsoft.AspNetCore.Mvc;

namespace Macro.WebApi.Controllers
{
    [ApiController]
    [Route("api/files")]
    public class FilesController : ControllerBase
    {
        private readonly IFileService _service;

        public FilesController(IFileService service)
        {
            _service = service;
        }

        [HttpGet("{id}/download")]
        public async Task<IActionResult> Download(int id)
        {
            var result = await _service.DescargarAsync(id);

            return File(result.stream, result.contentType, result.fileName);
        }

        [HttpGet("{id}/preview")]
        public async Task<IActionResult> Preview(int id)
        {
            var result = await _service.VerPreviewAsync(id);

            Response.Headers.CacheControl = "public,max-age=86400";

            return File(result.stream, result.contentType);
        }

        [HttpGet("{id}/view")]
        public async Task<IActionResult> View(int id)
        {
            var result = await _service.DescargarAsync(id);

            return File(result.stream, result.contentType);
        }

        [HttpGet("{id}/play")]
        public async Task<IActionResult> play(int id)
        {
            var result = await _service.DescargarAsync(id);

            var stream = result.stream;
            stream.Position = 0;

            Response.Headers["Accept-Ranges"] = "bytes";

            return new FileStreamResult(stream, "video/mp4")
            {
                EnableRangeProcessing = true
            };
        }
    }
}
