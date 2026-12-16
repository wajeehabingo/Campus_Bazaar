-- =========================================================================
-- 05_SeedData.sql
-- Seed data for CampusBazaarDb (idempotent so re-running won't fail)
-- Includes DS, SE, BDA, and APC
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Departments (DS, SE, BDA, APC)
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'DS')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'DS', N'Data Science');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'SE')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'SE', N'Software Engineering');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'BDA')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'BDA', N'Business Data Analytics');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'APC')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'APC', N'Applied Computing');
GO

-- 2. Users (including DS, SE, BDA, APC, and Admin)
-- 2. Users (DS class list + sample APC, BDA, and Admin)
DECLARE @DsDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'DS');
DECLARE @SeDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SE');
DECLARE @BdaDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'BDA');
DECLARE @ApcDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'APC');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-04')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Wajeeha Tariq', N'2025-DS-04', N'wajeeha@uet.edu.pk', N'SEED_HASH_PLACEHOLDER_1', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-14')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Momina Khan', N'2025-DS-14', N'momina@uet.edu.pk', N'SEED_HASH_PLACEHOLDER_2', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-APC-01')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sample APC Student', N'2025-APC-01', N'apc.student@uet.edu.pk', N'SEED_HASH_APC_1', N'Student', @ApcDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-BDA-01')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sample BDA Student', N'2025-BDA-01', N'bda.student@uet.edu.pk', N'SEED_HASH_BDA_1', N'Student', @BdaDeptId, N'Active');

-- Data Science (DS section A)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-1' OR Email = N'2025ds1@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'System Admin', N'ADMIN-01', N'admin@uet.edu.pk', N'SEED_HASH_ADMIN_PLACEHOLDER', N'Admin', @SeDeptId, N'Active');
    VALUES (N'Aqsa Mushtaq', N'2025-DS-1', N'2025ds1@uet.edu.pk', N'SEED_HASH_DS_1', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-2' OR Email = N'2025ds2@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Abdullah', N'2025-DS-2', N'2025ds2@uet.edu.pk', N'SEED_HASH_DS_2', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-3' OR Email = N'2025ds3@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad saad ur rehman', N'2025-DS-3', N'2025ds3@uet.edu.pk', N'SEED_HASH_DS_3', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-4' OR Email = N'2025ds4@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Wajeeha Fatima', N'2025-DS-4', N'2025ds4@uet.edu.pk', N'AQAAAAIAAYagAAAAEBZpA1EZFkACoQSdAvJHYFTZo4hH2JlpHdQVfngplF/Eg6Uc+JTcyGVy3KywuL5MlQ==', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-6' OR Email = N'2025ds6@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Aimen Khalid', N'2025-DS-6', N'2025ds6@uet.edu.pk', N'SEED_HASH_DS_6', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-7' OR Email = N'2025ds7@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Memmona Ikram', N'2025-DS-7', N'2025ds7@uet.edu.pk', N'SEED_HASH_DS_7', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-8' OR Email = N'2025ds8@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Haris', N'2025-DS-8', N'2025ds8@uet.edu.pk', N'SEED_HASH_DS_8', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-9' OR Email = N'2025ds9@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Arham Rafique', N'2025-DS-9', N'2025ds9@uet.edu.pk', N'SEED_HASH_DS_9', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-10' OR Email = N'2025ds10@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zunira Hanif', N'2025-DS-10', N'2025ds10@uet.edu.pk', N'SEED_HASH_DS_10', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-11' OR Email = N'2025ds11@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Adbul Rehman', N'2025-DS-11', N'2025ds11@uet.edu.pk', N'SEED_HASH_DS_11', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-12' OR Email = N'2025ds12@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Hamza Munir', N'2025-DS-12', N'2025ds12@uet.edu.pk', N'SEED_HASH_DS_12', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-13' OR Email = N'2025ds13@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zanira Mansoor', N'2025-DS-13', N'2025ds13@uet.edu.pk', N'SEED_HASH_DS_13', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-14' OR Email = N'2025ds14@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mominah Ashraf', N'2025-DS-14', N'2025ds14@uet.edu.pk', N'AQAAAAIAAYagAAAAEO2SqO4Y10MBDnJvw8ctGOwurO6WBq9hBq7MfEG5F6/oZCEepEz01Q8RqWrGAHongQ==', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-15' OR Email = N'2025ds15@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Amna Haseeb', N'2025-DS-15', N'2025ds15@uet.edu.pk', N'SEED_HASH_DS_15', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-16' OR Email = N'2025ds16@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Fatima Zafar', N'2025-DS-16', N'2025ds16@uet.edu.pk', N'SEED_HASH_DS_16', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-17' OR Email = N'2025ds17@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Kinza Rehman', N'2025-DS-17', N'2025ds17@uet.edu.pk', N'SEED_HASH_DS_17', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-18' OR Email = N'2025ds18@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Zain ul Abidin', N'2025-DS-18', N'2025ds18@uet.edu.pk', N'SEED_HASH_DS_18', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-19' OR Email = N'2025ds19@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zunira Rashid', N'2025-DS-19', N'2025ds19@uet.edu.pk', N'SEED_HASH_DS_19', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-20' OR Email = N'2025ds20@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Hassan Mehmood', N'2025-DS-20', N'2025ds20@uet.edu.pk', N'SEED_HASH_DS_20', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-21' OR Email = N'2025ds21@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Ali Hamza', N'2025-DS-21', N'2025ds21@uet.edu.pk', N'SEED_HASH_DS_21', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-22' OR Email = N'2025ds22@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Bismillah Batool', N'2025-DS-22', N'2025ds22@uet.edu.pk', N'SEED_HASH_DS_22', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-23' OR Email = N'2025ds23@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mubashira Aqeel', N'2025-DS-23', N'2025ds23@uet.edu.pk', N'SEED_HASH_DS_23', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-24' OR Email = N'2025ds24@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Faraz Pervaiz', N'2025-DS-24', N'2025ds24@uet.edu.pk', N'SEED_HASH_DS_24', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-25' OR Email = N'2025ds25@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Rida Ali', N'2025-DS-25', N'2025ds25@uet.edu.pk', N'SEED_HASH_DS_25', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-26' OR Email = N'2025ds26@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Fatima Azhar', N'2025-DS-26', N'2025ds26@uet.edu.pk', N'SEED_HASH_DS_26', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-27' OR Email = N'2025ds27@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Fatima Chaudhry', N'2025-DS-27', N'2025ds27@uet.edu.pk', N'SEED_HASH_DS_27', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-28' OR Email = N'2025ds28@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zanib Inam', N'2025-DS-28', N'2025ds28@uet.edu.pk', N'SEED_HASH_DS_28', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-29' OR Email = N'2025ds29@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Adeeba Iqbal', N'2025-DS-29', N'2025ds29@uet.edu.pk', N'SEED_HASH_DS_29', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-30' OR Email = N'2025ds30@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Nalain Muhammad', N'2025-DS-30', N'2025ds30@uet.edu.pk', N'SEED_HASH_DS_30', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-31' OR Email = N'2025ds31@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sadia Asjad', N'2025-DS-31', N'2025ds31@uet.edu.pk', N'SEED_HASH_DS_31', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-32' OR Email = N'2025ds32@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Shahram hussains', N'2025-DS-32', N'2025ds32@uet.edu.pk', N'SEED_HASH_DS_32', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-33' OR Email = N'2025ds33@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Amaan mohsin', N'2025-DS-33', N'2025ds33@uet.edu.pk', N'SEED_HASH_DS_33', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-34' OR Email = N'2025ds34@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Hassan Raza', N'2025-DS-34', N'2025ds34@uet.edu.pk', N'SEED_HASH_DS_34', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-35' OR Email = N'2025ds35@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Amir', N'2025-DS-35', N'2025ds35@uet.edu.pk', N'SEED_HASH_DS_35', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-36' OR Email = N'2025ds36@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mashood Arshad', N'2025-DS-36', N'2025ds36@uet.edu.pk', N'SEED_HASH_DS_36', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-37' OR Email = N'2025ds37@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Laiba Asif', N'2025-DS-37', N'2025ds37@uet.edu.pk', N'SEED_HASH_DS_37', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-39' OR Email = N'2025ds39@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Syeda Ayesha Sadiqqa', N'2025-DS-39', N'2025ds39@uet.edu.pk', N'SEED_HASH_DS_39', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-40' OR Email = N'2025ds40@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Kashaf Fatima', N'2025-DS-40', N'2025ds40@uet.edu.pk', N'SEED_HASH_DS_40', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-41' OR Email = N'2025ds41@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Manahil syed', N'2025-DS-41', N'2025ds41@uet.edu.pk', N'SEED_HASH_DS_41', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-42' OR Email = N'2025ds42@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Rana Abdurehman', N'2025-DS-42', N'2025ds42@uet.edu.pk', N'SEED_HASH_DS_42', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-43' OR Email = N'2025ds43@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Kiran Shazadi', N'2025-DS-43', N'2025ds43@uet.edu.pk', N'SEED_HASH_DS_43', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-44' OR Email = N'2025ds44@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Hooria Shahid', N'2025-DS-44', N'2025ds44@uet.edu.pk', N'SEED_HASH_DS_44', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-45' OR Email = N'2025ds45@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Wajih ul Raza', N'2025-DS-45', N'2025ds45@uet.edu.pk', N'SEED_HASH_DS_45', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-46' OR Email = N'2025ds46@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Meerab Sohail Chishti', N'2025-DS-46', N'2025ds46@uet.edu.pk', N'SEED_HASH_DS_46', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-47' OR Email = N'2025ds47@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Taha mansoor', N'2025-DS-47', N'2025ds47@uet.edu.pk', N'SEED_HASH_DS_47', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-48' OR Email = N'2025ds48@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mahnoor', N'2025-DS-48', N'2025ds48@uet.edu.pk', N'SEED_HASH_DS_48', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-50' OR Email = N'2025ds50@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Ali Ashraf', N'2025-DS-50', N'2025ds50@uet.edu.pk', N'SEED_HASH_DS_50', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-51' OR Email = N'2025ds51@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Subhan', N'2025-DS-51', N'2025ds51@uet.edu.pk', N'SEED_HASH_DS_51', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-52' OR Email = N'2025ds52@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Haroon Khurram', N'2025-DS-52', N'2025ds52@uet.edu.pk', N'SEED_HASH_DS_52', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-53' OR Email = N'2025ds53@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muzifa binte Aurangzaib', N'2025-DS-53', N'2025ds53@uet.edu.pk', N'SEED_HASH_DS_53', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-54' OR Email = N'2025ds54@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Aqsa Azam', N'2025-DS-54', N'2025ds54@uet.edu.pk', N'SEED_HASH_DS_54', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-55' OR Email = N'2025ds55@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Khadija Mansoor', N'2025-DS-55', N'2025ds55@uet.edu.pk', N'SEED_HASH_DS_55', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-81' OR Email = N'2025ds81@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Ibrahim', N'2025-DS-81', N'2025ds81@uet.edu.pk', N'SEED_HASH_DS_81', N'Student', @DsDeptId, N'Active');

--SE(Afternoon Section A)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-201' OR Email = N'2025se201@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Khadija sohail', N'2025-SE-201', N'2025se201@uet.edu.pk', N'SEED_HASH_SE_201', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-203' OR Email = N'2025se203@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Manahil fatima', N'2025-SE-203', N'2025se203@uet.edu.pk', N'SEED_HASH_SE_203', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-205' OR Email = N'2025se205@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mudasira Fatima', N'2025-SE-205', N'2025se205@uet.edu.pk', N'SEED_HASH_SE_205', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-207' OR Email = N'2025se207@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muneeba Tahir', N'2025-SE-207', N'2025se207@uet.edu.pk', N'SEED_HASH_SE_207', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-208' OR Email = N'2025se208@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Nimra Arshad', N'2025-SE-208', N'2025se208@uet.edu.pk', N'SEED_HASH_SE_208', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-209' OR Email = N'2025se209@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Alizay hassan', N'2025-SE-209', N'2025se209@uet.edu.pk', N'SEED_HASH_SE_209', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-210' OR Email = N'2025se210@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Hanzla Hanif', N'2025-SE-210', N'2025se210@uet.edu.pk', N'SEED_HASH_SE_210', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-211' OR Email = N'2025se211@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Umaima', N'2025-SE-211', N'2025se211@uet.edu.pk', N'SEED_HASH_SE_211', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-212' OR Email = N'2025se212@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Adeel Ahmad', N'2025-SE-212', N'2025se212@uet.edu.pk', N'SEED_HASH_SE_212', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-213' OR Email = N'2025se213@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Ahmad', N'2025-SE-213', N'2025se213@uet.edu.pk', N'SEED_HASH_SE_213', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-214' OR Email = N'2025se214@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zaheer Ishfaq', N'2025-SE-214', N'2025se214@uet.edu.pk', N'SEED_HASH_SE_214', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-215' OR Email = N'2025se215@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Fajal noor', N'2025-SE-215', N'2025se215@uet.edu.pk', N'SEED_HASH_SE_215', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-216' OR Email = N'2025se216@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Meerab Attaria', N'2025-SE-216', N'2025se216@uet.edu.pk', N'SEED_HASH_SE_216', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-217' OR Email = N'2025se217@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Abid Mehmood', N'2025-SE-217', N'2025se217@uet.edu.pk', N'SEED_HASH_SE_217', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-218' OR Email = N'2025se218@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Danyal shoaib', N'2025-SE-218', N'2025se218@uet.edu.pk', N'SEED_HASH_SE_218', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-219' OR Email = N'2025se219@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Abdullah Rehman', N'2025-SE-219', N'2025se219@uet.edu.pk', N'SEED_HASH_SE_219', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-220' OR Email = N'2025se220@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Mudassir Saeed', N'2025-SE-220', N'2025se220@uet.edu.pk', N'SEED_HASH_SE_220', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-221' OR Email = N'2025se221@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'M.Munir', N'2025-SE-221', N'2025se221@uet.edu.pk', N'SEED_HASH_SE_221', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-222' OR Email = N'2025se222@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Faizan Mustafa', N'2025-SE-222', N'2025se222@uet.edu.pk', N'SEED_HASH_SE_222', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-223' OR Email = N'2025se223@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Daniyal Aziz', N'2025-SE-223', N'2025se223@uet.edu.pk', N'SEED_HASH_SE_223', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-224' OR Email = N'2025se224@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad waleed', N'2025-SE-224', N'2025se224@uet.edu.pk', N'SEED_HASH_SE_224', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-225' OR Email = N'2025se225@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Abdul Rehman', N'2025-SE-225', N'2025se225@uet.edu.pk', N'SEED_HASH_SE_225', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-226' OR Email = N'2025se226@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Ahmad lodhi', N'2025-SE-226', N'2025se226@uet.edu.pk', N'SEED_HASH_SE_226', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-227' OR Email = N'2025se227@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Hamza ALi', N'2025-SE-227', N'2025se227@uet.edu.pk', N'SEED_HASH_SE_227', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-228' OR Email = N'2025se228@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Hassan habib', N'2025-SE-228', N'2025se228@uet.edu.pk', N'SEED_HASH_SE_228', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-229' OR Email = N'2025se229@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Raheemullah Wardag', N'2025-SE-229', N'2025se229@uet.edu.pk', N'SEED_HASH_SE_229', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-231' OR Email = N'2025se231@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Aqib mustafa', N'2025-SE-231', N'2025se231@uet.edu.pk', N'SEED_HASH_SE_231', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-232' OR Email = N'2025se232@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Abdullah Liaqat', N'2025-SE-232', N'2025se232@uet.edu.pk', N'SEED_HASH_SE_232', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-233' OR Email = N'2025se233@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Alia Batool', N'2025-SE-233', N'2025se233@uet.edu.pk', N'SEED_HASH_SE_233', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-234' OR Email = N'2025se234@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Ahsan Sadiq', N'2025-SE-234', N'2025se234@uet.edu.pk', N'SEED_HASH_SE_234', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-235' OR Email = N'2025se235@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Wareesha', N'2025-SE-235', N'2025se235@uet.edu.pk', N'SEED_HASH_SE_235', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-236' OR Email = N'2025se236@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Zymal Amir', N'2025-SE-236', N'2025se236@uet.edu.pk', N'SEED_HASH_SE_236', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-237' OR Email = N'2025se237@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Fiza Azam', N'2025-SE-237', N'2025se237@uet.edu.pk', N'SEED_HASH_SE_237', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-238' OR Email = N'2025se238@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Uswae hasna', N'2025-SE-238', N'2025se238@uet.edu.pk', N'SEED_HASH_SE_238', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-239' OR Email = N'2025se239@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'M.Safeer', N'2025-SE-239', N'2025se239@uet.edu.pk', N'SEED_HASH_SE_239', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-240' OR Email = N'2025se240@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Saleeha Maryam', N'2025-SE-240', N'2025se240@uet.edu.pk', N'SEED_HASH_SE_240', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-241' OR Email = N'2025se241@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Adessha Fareed', N'2025-SE-241', N'2025se241@uet.edu.pk', N'SEED_HASH_SE_241', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-242' OR Email = N'2025se242@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Rizwan Ali', N'2025-SE-242', N'2025se242@uet.edu.pk', N'SEED_HASH_SE_242', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-243' OR Email = N'2025se243@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Laiba', N'2025-SE-243', N'2025se243@uet.edu.pk', N'SEED_HASH_SE_243', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-244' OR Email = N'2025se244@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Farhan Ali', N'2025-SE-244', N'2025se244@uet.edu.pk', N'SEED_HASH_SE_244', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-245' OR Email = N'2025se245@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Arooj Fatima', N'2025-SE-245', N'2025se245@uet.edu.pk', N'SEED_HASH_SE_245', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-246' OR Email = N'2025se246@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Usama kamran', N'2025-SE-246', N'2025se246@uet.edu.pk', N'SEED_HASH_SE_246', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-247' OR Email = N'2025se247@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Bisma Burhan', N'2025-SE-247', N'2025se247@uet.edu.pk', N'SEED_HASH_SE_247', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-249' OR Email = N'2025se249@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Soha Asif Jan', N'2025-SE-249', N'2025se249@uet.edu.pk', N'SEED_HASH_SE_249', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-250' OR Email = N'2025se250@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Ammanullah', N'2025-SE-250', N'2025se250@uet.edu.pk', N'SEED_HASH_SE_250', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-251' OR Email = N'2025se251@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Umar ashraf', N'2025-SE-251', N'2025se251@uet.edu.pk', N'SEED_HASH_SE_251', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-252' OR Email = N'2025se252@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Muhammad Ali haider', N'2025-SE-252', N'2025se252@uet.edu.pk', N'SEED_HASH_SE_252', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-255' OR Email = N'2025se255@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Esha Nisar', N'2025-SE-255', N'2025se255@uet.edu.pk', N'SEED_HASH_SE_255', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-301' OR Email = N'2025se301@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sehrish Saleem', N'2025-SE-301', N'2025se301@uet.edu.pk', N'SEED_HASH_SE_301', N'Student', @SeDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-SE-302' OR Email = N'2025se302@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Eshal Azhar', N'2025-SE-302', N'2025se302@uet.edu.pk', N'SEED_HASH_SE_302', N'Student', @SeDeptId, N'Active');

-- Sample APC, BDA, and Admin
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-APC-01' OR Email = N'apc.student@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sample APC Student', N'2025-APC-01', N'apc.student@uet.edu.pk', N'AQAAAAIAAYagAAAAEBABis7nS+gPkYQ5UsVM3gg4T53A/OTplMwMgAsF6zomcGhWRTonzd6nOYo7MTqKRQ==', N'Student', @ApcDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-BDA-01' OR Email = N'bda.student@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sample BDA Student', N'2025-BDA-01', N'bda.student@uet.edu.pk', N'AQAAAAIAAYagAAAAEO8Pm+4WJJtiWF6oIKM6tEOQquoWrP0V/t0ZRmMF6iKSp2Di2akdr2sPyRrF9udW8A==', N'Student', @BdaDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'ADMIN-01' OR Email = N'admin@uet.edu.pk')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'System Admin', N'ADMIN-01', N'admin@uet.edu.pk', N'AQAAAAIAAYagAAAAEJOIv4XooOHcYY02IGnRQCJZuElm91N5Ik3Q/d5UdvJ6iscYYsI6ssHAtgwwpFeKSQ==', N'Admin', @SeDeptId, N'Active');
GO

-- 3. Courses (including DS, SE, BDA, and APC)
DECLARE @DsDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'DS');
DECLARE @SeDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SE');
DECLARE @BdaDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'BDA');
DECLARE @ApcDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'APC');

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'CSC-200')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'CSC-200', N'Data Structures and Algorithms', @DsDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'SE-301')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'SE-301', N'Software Engineering Principles', @SeDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'BDA-101')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'BDA-101', N'Introduction to Business Data Analytics', @BdaDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'APC-101')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'APC-101', N'Introduction to Applied Computing', @ApcDeptId);
GO

-- 4. Published Resources (Valid FKs, Status = 'Published', relative StorageKey, FileSize <= 1048576)
DECLARE @User1Id INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-04');
DECLARE @User1Id INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-4');
DECLARE @User2Id INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-14');
DECLARE @UserApcId INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-APC-01');
DECLARE @Csc200Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'CSC-200');
DECLARE @Se301Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'SE-301');
DECLARE @Apc101Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'APC-101');

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Introduction to Database Systems')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Introduction to Database Systems',
        N'Lecture notes on relational schema design and SQL queries.',
        N'uploads/resources/db_intro.pdf',
        N'PDF',
        524288,
        N'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855',
        @Csc200Id,
        @User1Id,
        N'Published'
    );

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Software Architecture & Design Patterns')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Software Architecture & Design Patterns',
        N'Summary slides covering layered architecture and DTO projections.',
        N'uploads/resources/se_architecture.pdf',
        N'PDF',
        262144,
        N'8F434346648F6B96DF89DDA901C5176B10A6D83961DD3C1AC88B59B2DC327AA4',
        @Se301Id,
        @User2Id,
        N'Published'
    );

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Applied Computing Foundations')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Applied Computing Foundations',
        N'Introductory notes for Applied Computing students.',
        N'uploads/resources/apc_foundations.pdf',
        N'PDF',
        131072,
        N'4B227777D4DD1FC61C6F884F48641D02B4D121D3FD328CB08B5531FCACDABF8A',
        @Apc101Id,
        @UserApcId,
        N'Published'
    );
GO

