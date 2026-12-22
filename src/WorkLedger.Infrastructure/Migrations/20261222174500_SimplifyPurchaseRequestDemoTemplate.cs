using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkLedger.Infrastructure.Migrations;

[DbContext(typeof(WorkflowDbContext))]
[Migration("20261222174500_SimplifyPurchaseRequestDemoTemplate")]
public partial class SimplifyPurchaseRequestDemoTemplate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE [Templates]
            SET [SchemaJson] = '{"fields":["description"]}'
            WHERE [Id] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
              AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9';

            UPDATE [Submissions]
            SET [PayloadJson] = CONCAT(
                    '{"description":"Purchase request for ',
                    JSON_VALUE([PayloadJson], '$.quantity'),
                    ' ',
                    JSON_VALUE([PayloadJson], '$.itemDescription'),
                    ' from ',
                    JSON_VALUE([PayloadJson], '$.vendor'),
                    '."}'
                ),
                [UpdatedAt] = '2026-12-22T17:45:00.0000000-06:00'
            WHERE [TemplateId] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
              AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND ISJSON([PayloadJson]) = 1;

            IF EXISTS (
                SELECT 1
                FROM [Templates]
                WHERE [Id] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
                  AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
            )
              AND NOT EXISTS (
                  SELECT 1
                  FROM [AuditEvents]
                  WHERE [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
                    AND [EntityType] = 'WorkflowTemplate'
                    AND [EntityId] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
                    AND [Action] = 'Updated'
                    AND [SummaryJson] = '{"change":"Simplified schema to description field"}'
              )
            BEGIN
                INSERT INTO [AuditEvents] (
                    [TenantId], [EntityType], [EntityId], [Action],
                    [ActorUserId], [SummaryJson], [OccurredAt]
                )
                VALUES (
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'WorkflowTemplate',
                    '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7',
                    'Updated',
                    'system-migration',
                    '{"change":"Simplified schema to description field"}',
                    '2026-12-22T17:45:00.0000000-06:00'
                );
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE [Templates]
            SET [SchemaJson] = '{"fields":[{"name":"vendor","label":"Vendor","type":"text","required":true},{"name":"itemDescription","label":"Item Description","type":"textarea","required":true},{"name":"costCenter","label":"Cost Center","type":"text","required":true},{"name":"quantity","label":"Quantity","type":"number","required":true},{"name":"estimatedTotal","label":"Estimated Total (USD)","type":"currency","required":true},{"name":"neededBy","label":"Needed By","type":"date","required":true}]}'
            WHERE [Id] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
              AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9';

            UPDATE [Submissions]
            SET [PayloadJson] = '{"vendor":"Northstar Office Solutions","itemDescription":"Twenty-seven-inch monitors for the customer success team","costCenter":"CS-420","quantity":4,"estimatedTotal":1196.00,"neededBy":"2027-01-12"}',
                [UpdatedAt] = '2026-12-22T08:40:00.0000000-06:00'
            WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202'
              AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9';

            DELETE FROM [AuditEvents]
            WHERE [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND [EntityType] = 'WorkflowTemplate'
              AND [EntityId] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
              AND [Action] = 'Updated'
              AND [SummaryJson] = '{"change":"Simplified schema to description field"}';
            """);
    }
}
