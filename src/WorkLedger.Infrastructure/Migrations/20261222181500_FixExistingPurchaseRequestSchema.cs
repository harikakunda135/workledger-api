using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkLedger.Infrastructure.Migrations;

[DbContext(typeof(WorkflowDbContext))]
[Migration("20261222181500_FixExistingPurchaseRequestSchema")]
public partial class FixExistingPurchaseRequestSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE [Templates]
            SET [SchemaJson] = '{"fields":["vendor","description","costCenter","quantity","estimatedTotal","neededBy"]}'
            WHERE [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND [Code] = 'PURCHASE_REQUEST';

            UPDATE submissions
            SET [PayloadJson] = '{"vendor":"Northstar Office Solutions","description":"Twenty-seven-inch monitors for the customer success team","costCenter":"CS-420","quantity":4,"estimatedTotal":1196.00,"neededBy":"2027-01-12"}',
                [UpdatedAt] = '2026-12-22T18:15:00.0000000-06:00'
            FROM [Submissions] submissions
            INNER JOIN [Templates] templates ON templates.[Id] = submissions.[TemplateId]
            WHERE submissions.[TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND templates.[Code] = 'PURCHASE_REQUEST'
              AND ISJSON(submissions.[PayloadJson]) = 1;

            INSERT INTO [AuditEvents] (
                [TenantId], [EntityType], [EntityId], [Action],
                [ActorUserId], [SummaryJson], [OccurredAt]
            )
            SELECT
                templates.[TenantId],
                'WorkflowTemplate',
                CONVERT(nvarchar(200), templates.[Id]),
                'Updated',
                'system-migration',
                '{"change":"Simplified schema to flat fields"}',
                '2026-12-22T18:15:00.0000000-06:00'
            FROM [Templates] templates
            WHERE templates.[TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND templates.[Code] = 'PURCHASE_REQUEST'
              AND NOT EXISTS (
                  SELECT 1
                  FROM [AuditEvents] audit
                  WHERE audit.[TenantId] = templates.[TenantId]
                    AND audit.[EntityType] = 'WorkflowTemplate'
                    AND audit.[EntityId] = CONVERT(nvarchar(200), templates.[Id])
                    AND audit.[Action] = 'Updated'
                    AND audit.[SummaryJson] = '{"change":"Simplified schema to flat fields"}'
              );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DELETE FROM [AuditEvents]
            WHERE [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND [EntityType] = 'WorkflowTemplate'
              AND [Action] = 'Updated'
              AND [SummaryJson] = '{"change":"Simplified schema to flat fields"}'
              AND [OccurredAt] = '2026-12-22T18:15:00.0000000-06:00';
            """);
    }
}
