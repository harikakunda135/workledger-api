using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkLedger.Api.Controllers;
using WorkLedger.Core;
using WorkLedger.Infrastructure;

namespace WorkLedger.Tests;

public class JsonSchemaValidatorTests
{
    private const string TimesheetSchema =
        """
        {
          "type":"object",
          "properties":{
            "employeeName":{"type":"string","minLength":1},
            "weekEnding":{"type":"string","format":"date"},
            "project":{"type":"string","enum":["Northwind modernization","Atlas platform"]},
            "totalHours":{"type":"number","minimum":1,"maximum":80},
            "notes":{"type":"string"}
          },
          "required":["employeeName","weekEnding","project","totalHours"]
        }
        """;

    [Fact]
    public void ValidTimesheetPassesValidation()
    {
        var payload =
            """
            {
              "employeeName":"Maya Thompson",
              "weekEnding":"2026-12-25",
              "project":"Northwind modernization",
              "totalHours":40
            }
            """;

        Assert.Empty(JsonSchemaValidator.Validate(payload, TimesheetSchema));
    }

    [Fact]
    public void InvalidTimesheetReportsActionableErrors()
    {
        var payload =
            """
            {
              "employeeName":"",
              "weekEnding":"not-a-date",
              "project":"Unknown project",
              "totalHours":90
            }
            """;

        var errors = JsonSchemaValidator.Validate(payload, TimesheetSchema);

        Assert.Contains("Field 'employeeName' is required.", errors);
        Assert.Contains("Field 'weekEnding' must be a valid date.", errors);
        Assert.Contains("Field 'project' contains an unsupported value.", errors);
        Assert.Contains("Field 'totalHours' must be at most 80.", errors);
    }

    [Fact]
    public void LegacyFieldSchemasRemainCompatible()
    {
        var legacySchema = """{"fields":[{"name":"businessPurpose","type":"textarea"}]}""";

        Assert.Empty(JsonSchemaValidator.Validate("""{"businessPurpose":"Client visit"}""", legacySchema));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"properties":[]}""")]
    [InlineData("""{"properties":{"amount":42}}""")]
    [InlineData("""{"properties":{"amount":{"type":"object"}}}""")]
    [InlineData("""{"properties":{"amount":{"type":"number","minimum":"1"}}}""")]
    [InlineData("""{"properties":{"amount":{"type":"number","minimum":2,"maximum":1}}}""")]
    [InlineData("""{"properties":{"amount":{"type":"number"}},"required":[42]}""")]
    [InlineData("""{"properties":{"amount":{"type":"number"}},"required":["other"]}""")]
    [InlineData("""{"properties":{"name":{"type":"string","pattern":"x"}}}""")]
    [InlineData("""{"properties":{"items":{"type":"array","items":{"type":"object"}}}}""")]
    [InlineData("""{"fields":[{"name":"amount","type":"unknown"}]}""")]
    public void InvalidOrUnsupportedSchemasAreRejected(string schema)
    {
        Assert.NotEmpty(JsonSchemaValidator.ValidateSchema(schema));
    }

    [Fact]
    public void StoredInvalidSchemaReturnsValidationErrorsInsteadOfThrowing()
    {
        Assert.NotEmpty(JsonSchemaValidator.Validate("{}", "not json"));
        Assert.NotEmpty(JsonSchemaValidator.Validate("{}", "[]"));
        Assert.NotEmpty(JsonSchemaValidator.Validate("{}", """{"properties":{"x":42}}"""));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{"properties":{"amount":{"type":"object"}}}""")]
    public async Task TemplateCreationRejectsInvalidSchemaBeforeDatabaseWrites(string schema)
    {
        var tenant = new TestTenantContext();
        using var db = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=localhost;Database=placeholder;User Id=placeholder;Password=placeholder;")
            .Options, tenant);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        using var provider = services.BuildServiceProvider();
        var httpContext = new DefaultHttpContext
        {
            RequestServices = provider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("oid", "writer")], "test"))
        };
        var controller = new TemplatesController(db, tenant)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.Create(
            new CreateTemplateRequest("TEST", "Test", schema), CancellationToken.None);

        var response = Assert.IsType<BadRequestObjectResult>(result);
        var details = Assert.IsType<ValidationProblemDetails>(response.Value);
        Assert.Contains("schemaJson", details.Errors.Keys);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public void ArrayItemTypesAreValidated()
    {
        const string schema = """{"properties":{"dependents":{"type":"array","items":{"type":"string"}}}}""";

        Assert.Empty(JsonSchemaValidator.ValidateSchema(schema));
        Assert.Empty(JsonSchemaValidator.Validate("""{"dependents":["Ada"]}""", schema));
        Assert.Contains("Field 'dependents' must contain only strings.",
            JsonSchemaValidator.Validate("""{"dependents":["Ada",1]}""", schema));
    }

    [Fact]
    public void LegacyNamedFieldsValidateRequiredValuesWithoutAssumingTypes()
    {
        const string schema = """{"fields":["vendor","quantity","dependents"]}""";

        Assert.Empty(JsonSchemaValidator.ValidateSchema(schema));
        Assert.Empty(JsonSchemaValidator.Validate("""{"vendor":"Example","quantity":4}""", schema));
        Assert.Contains("Field 'quantity' is required.",
            JsonSchemaValidator.Validate("""{"vendor":"Example"}""", schema));
        Assert.Contains("Payload must be a JSON object.", JsonSchemaValidator.Validate("[]", schema));
    }

    [Fact]
    public void LegacyFieldDefinitionsValidateRequiredTypeAndOptions()
    {
        const string schema = """
            {"fields":[
              {"name":"expenseType","type":"select","required":true,"options":["Travel","Meals"]},
              {"name":"amount","type":"currency","required":true},
              {"name":"expenseDate","type":"date","required":true}
            ]}
            """;

        Assert.Empty(JsonSchemaValidator.ValidateSchema(schema));
        Assert.Empty(JsonSchemaValidator.Validate(
            """{"expenseType":"Travel","amount":42.5,"expenseDate":"2026-12-18"}""", schema));
        var errors = JsonSchemaValidator.Validate(
            """{"expenseType":"Other","amount":"42","expenseDate":"invalid"}""", schema);
        Assert.Contains("Field 'expenseType' contains an unsupported value.", errors);
        Assert.Contains("Field 'amount' has an invalid value type.", errors);
        Assert.Contains("Field 'expenseDate' must be a valid date.", errors);
    }

    private sealed class TestTenantContext : ITenantContext
    {
        public Guid TenantId { get; } = Guid.NewGuid();
    }
}
