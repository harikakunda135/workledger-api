using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkLedger.Infrastructure.Migrations;

[DbContext(typeof(WorkflowDbContext))]
[Migration("20261222155000_SeedDemoData")]
public partial class SeedDemoData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF NOT EXISTS (SELECT 1 FROM [Tenants] WHERE [Id] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9')
            BEGIN
                INSERT INTO [Tenants] ([Id], [Name], [Slug], [CreatedAt])
                VALUES (
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'WorkLedger Demo',
                    'workledger-demo',
                    '2026-12-22T09:00:00.0000000-06:00'
                );
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM [Templates]
                WHERE [Id] = '9d6b1b08-3523-4c21-9b03-43d5e0253cfc'
                   OR ([TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9' AND [Code] = 'EXPENSE_REPORT')
            )
            BEGIN
                INSERT INTO [Templates] ([Id], [TenantId], [Code], [Name], [SchemaJson], [IsActive])
                VALUES (
                    '9d6b1b08-3523-4c21-9b03-43d5e0253cfc',
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'EXPENSE_REPORT',
                    'Employee Expense Report',
                    '{"fields":[{"name":"expenseType","label":"Expense Type","type":"select","required":true,"options":["Travel","Meals","Supplies","Training"]},{"name":"businessPurpose","label":"Business Purpose","type":"textarea","required":true},{"name":"expenseDate","label":"Expense Date","type":"date","required":true},{"name":"amount","label":"Amount (USD)","type":"currency","required":true},{"name":"receiptReference","label":"Receipt Reference","type":"text","required":false}]}',
                    1
                );
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM [Templates]
                WHERE [Id] = '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
                   OR ([TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9' AND [Code] = 'PURCHASE_REQUEST')
            )
            BEGIN
                INSERT INTO [Templates] ([Id], [TenantId], [Code], [Name], [SchemaJson], [IsActive])
                VALUES (
                    '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7',
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'PURCHASE_REQUEST',
                    'Purchase Request',
                    '{"fields":[{"name":"vendor","label":"Vendor","type":"text","required":true},{"name":"itemDescription","label":"Item Description","type":"textarea","required":true},{"name":"costCenter","label":"Cost Center","type":"text","required":true},{"name":"quantity","label":"Quantity","type":"number","required":true},{"name":"estimatedTotal","label":"Estimated Total (USD)","type":"currency","required":true},{"name":"neededBy","label":"Needed By","type":"date","required":true}]}',
                    1
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM [Submissions] WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1201')
            BEGIN
                INSERT INTO [Submissions] (
                    [Id], [TenantId], [TemplateId], [CreatedByUserId], [Status],
                    [PayloadJson], [IdempotencyKey], [CreatedAt], [UpdatedAt]
                )
                VALUES (
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1201',
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    '9d6b1b08-3523-4c21-9b03-43d5e0253cfc',
                    'demo.employee@workledger.example',
                    'Draft',
                    '{"expenseType":"Travel","businessPurpose":"Client implementation workshop in Dallas","expenseDate":"2026-12-18","amount":486.72,"receiptReference":"ER-2026-12018"}',
                    'seed-expense-2026-12018',
                    '2026-12-22T10:15:00.0000000-06:00',
                    '2026-12-22T10:15:00.0000000-06:00'
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM [Submissions] WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202')
            BEGIN
                INSERT INTO [Submissions] (
                    [Id], [TenantId], [TemplateId], [CreatedByUserId], [Status],
                    [PayloadJson], [IdempotencyKey], [CreatedAt], [UpdatedAt]
                )
                VALUES (
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202',
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7',
                    'demo.employee@workledger.example',
                    'InReview',
                    '{"vendor":"Northstar Office Solutions","itemDescription":"Twenty-seven-inch monitors for the customer success team","costCenter":"CS-420","quantity":4,"estimatedTotal":1196.00,"neededBy":"2027-01-12"}',
                    'seed-purchase-2026-12019',
                    '2026-12-20T14:35:00.0000000-06:00',
                    '2026-12-22T08:40:00.0000000-06:00'
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM [Submissions] WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203')
            BEGIN
                INSERT INTO [Submissions] (
                    [Id], [TenantId], [TemplateId], [CreatedByUserId], [Status],
                    [PayloadJson], [IdempotencyKey], [CreatedAt], [UpdatedAt]
                )
                VALUES (
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203',
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    '9d6b1b08-3523-4c21-9b03-43d5e0253cfc',
                    'demo.manager@workledger.example',
                    'Approved',
                    '{"expenseType":"Training","businessPurpose":"Microsoft cloud architecture certification course","expenseDate":"2026-12-15","amount":795.00,"receiptReference":"ER-2026-12015"}',
                    'seed-expense-2026-12015',
                    '2026-12-15T11:20:00.0000000-06:00',
                    '2026-12-19T16:05:00.0000000-06:00'
                );
            END;

            INSERT INTO [AuditEvents] (
                [TenantId], [EntityType], [EntityId], [Action],
                [ActorUserId], [SummaryJson], [OccurredAt]
            )
            SELECT
                [TenantId], 'Submission', CONVERT(nvarchar(200), [Id]), 'Created',
                [CreatedByUserId],
                CONCAT('{"templateId":"', CONVERT(nvarchar(36), [TemplateId]), '","status":"Draft"}'),
                [CreatedAt]
            FROM [Submissions]
            WHERE [Id] IN (
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1201',
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202',
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203'
                )
              AND NOT EXISTS (
                  SELECT 1
                  FROM [AuditEvents]
                  WHERE [EntityId] = CONVERT(nvarchar(200), [Submissions].[Id])
                    AND [Action] = 'Created'
              );

            IF EXISTS (
                SELECT 1
                FROM [Submissions]
                WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202'
                  AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
            )
              AND NOT EXISTS (
                  SELECT 1
                  FROM [AuditEvents]
                  WHERE [EntityId] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202'
                    AND [Action] = 'Transitioned'
              )
            BEGIN
                INSERT INTO [AuditEvents] (
                    [TenantId], [EntityType], [EntityId], [Action],
                    [ActorUserId], [SummaryJson], [OccurredAt]
                )
                VALUES (
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'Submission',
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202',
                    'Transitioned',
                    'demo.reviewer@workledger.example',
                    '{"from":"Draft","to":"InReview","reason":"Submitted for purchasing review"}',
                    '2026-12-22T08:40:00.0000000-06:00'
                );
            END;

            IF EXISTS (
                SELECT 1
                FROM [Submissions]
                WHERE [Id] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203'
                  AND [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
            )
              AND NOT EXISTS (
                  SELECT 1
                  FROM [AuditEvents]
                  WHERE [EntityId] = 'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203'
                    AND [Action] = 'Transitioned'
                    AND [SummaryJson] LIKE '%"to":"Approved"%'
              )
            BEGIN
                INSERT INTO [AuditEvents] (
                    [TenantId], [EntityType], [EntityId], [Action],
                    [ActorUserId], [SummaryJson], [OccurredAt]
                )
                VALUES (
                    '7ada774b-a422-4f34-b1f7-f9b5d8e749e9',
                    'Submission',
                    'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203',
                    'Transitioned',
                    'demo.reviewer@workledger.example',
                    '{"from":"InReview","to":"Approved","reason":"Receipt and business purpose verified"}',
                    '2026-12-19T16:05:00.0000000-06:00'
                );
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DELETE FROM [AuditEvents]
            WHERE [TenantId] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND [EntityId] IN (
                  'c4de1170-6c55-4b44-8f6b-1d8f0f3e1201',
                  'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202',
                  'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203'
              );

            DELETE FROM [Submissions]
            WHERE [Id] IN (
                'c4de1170-6c55-4b44-8f6b-1d8f0f3e1201',
                'c4de1170-6c55-4b44-8f6b-1d8f0f3e1202',
                'c4de1170-6c55-4b44-8f6b-1d8f0f3e1203'
            );

            DELETE FROM [Templates]
            WHERE [Id] IN (
                '9d6b1b08-3523-4c21-9b03-43d5e0253cfc',
                '71c7f1ae-64f4-4a33-bb1d-5c29ca8e16d7'
            )
              AND NOT EXISTS (
                  SELECT 1
                  FROM [Submissions]
                  WHERE [TemplateId] = [Templates].[Id]
              );

            DELETE FROM [Tenants]
            WHERE [Id] = '7ada774b-a422-4f34-b1f7-f9b5d8e749e9'
              AND NOT EXISTS (
                  SELECT 1 FROM [Templates]
                  WHERE [TenantId] = [Tenants].[Id]
              )
              AND NOT EXISTS (
                  SELECT 1 FROM [Submissions]
                  WHERE [TenantId] = [Tenants].[Id]
              );
            """);
    }
}
