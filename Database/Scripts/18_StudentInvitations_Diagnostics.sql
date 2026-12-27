/* Read-only diagnostics for student invitation setup. Run in the database configured for the API. */
SELECT
    DB_NAME() AS CurrentDatabase,
    @@SERVERNAME AS SqlServerName,
    OBJECT_ID(N'dbo.Departments', N'U') AS DepartmentsObjectId,
    OBJECT_ID(N'dbo.Users', N'U') AS UsersObjectId,
    OBJECT_ID(N'dbo.StudentInvitations', N'U') AS StudentInvitationsObjectId;
GO

SELECT
    c.name AS ColumnName,
    TYPE_NAME(c.user_type_id) AS DataType,
    c.max_length AS MaxLengthBytes,
    c.is_nullable AS IsNullable
FROM sys.columns AS c
WHERE c.object_id = OBJECT_ID(N'dbo.StudentInvitations')
ORDER BY c.column_id;
GO

SELECT
    kc.name AS ConstraintName,
    kc.type_desc AS ConstraintType,
    COL_NAME(ic.object_id, ic.column_id) AS KeyColumn,
    ic.key_ordinal AS KeyOrdinal
FROM sys.key_constraints AS kc
INNER JOIN sys.index_columns AS ic
    ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
WHERE kc.parent_object_id = OBJECT_ID(N'dbo.StudentInvitations')
ORDER BY kc.name, ic.key_ordinal;
GO

SELECT
    fk.name AS ForeignKeyName,
    OBJECT_SCHEMA_NAME(fk.parent_object_id) + N'.' + OBJECT_NAME(fk.parent_object_id) AS ParentTable,
    COL_NAME(fkc.parent_object_id, fkc.parent_column_id) AS ParentColumn,
    OBJECT_SCHEMA_NAME(fk.referenced_object_id) + N'.' + OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable,
    COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) AS ReferencedColumn
FROM sys.foreign_keys AS fk
INNER JOIN sys.foreign_key_columns AS fkc ON fkc.constraint_object_id = fk.object_id
WHERE fk.parent_object_id = OBJECT_ID(N'dbo.StudentInvitations');
GO

SELECT DepartmentId, DepartmentCode, DepartmentName
FROM dbo.Departments
ORDER BY DepartmentCode;
GO

