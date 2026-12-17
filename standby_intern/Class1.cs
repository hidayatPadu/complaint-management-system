using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using standby_intern.Models;

namespace standby_intern.Controllers;

[ApiController]
[Route("Pelajar")]
public class TestController : ControllerBase 
{
   
    [HttpPost]
    public IActionResult CreatePelajar([FromBody] Pelajar pelajar)
    {
        return Ok(pelajar);
    }
}



