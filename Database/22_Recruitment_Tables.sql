-- ============================================================
-- Recruitment / Careers module
-- ============================================================
USE WorkforceManagement;
GO

IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='CareerPageSections' AND xtype='U')
CREATE TABLE CareerPageSections (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    SectionKey  NVARCHAR(50)  NOT NULL,
    Title       NVARCHAR(500) NULL,
    Subtitle    NVARCHAR(500) NULL,
    Content     NVARCHAR(MAX) NULL,
    ImageUrl    NVARCHAR(1000) NULL,
    ExtraJson   NVARCHAR(MAX) NULL,
    SortOrder   INT NOT NULL DEFAULT 0,
    IsActive    BIT NOT NULL DEFAULT 1,
    UpdatedAt   DATETIME2 NULL,
    UpdatedBy   INT NULL,
    CONSTRAINT UQ_CareerPageSections_Key UNIQUE (SectionKey)
);
GO

IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='JobPostings' AND xtype='U')
CREATE TABLE JobPostings (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    Title        NVARCHAR(300) NOT NULL,
    Slug         NVARCHAR(300) NOT NULL,
    Department   NVARCHAR(200) NULL,
    Location     NVARCHAR(200) NULL,
    StoreId      INT NULL REFERENCES Stores(Id),
    Description  NVARCHAR(MAX) NULL,
    Requirements NVARCHAR(MAX) NULL,
    Benefits     NVARCHAR(MAX) NULL,
    Status       NVARCHAR(20) NOT NULL DEFAULT 'Draft'
                 CONSTRAINT CK_JobPostings_Status CHECK (Status IN ('Draft','Open','Closed')),
    PublishedAt  DATETIME2 NULL,
    ClosedAt     DATETIME2 NULL,
    CreatedAt    DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt    DATETIME2 NULL,
    CONSTRAINT UQ_JobPostings_Slug UNIQUE (Slug)
);
GO

IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='JobApplications' AND xtype='U')
CREATE TABLE JobApplications (
    Id                INT IDENTITY(1,1) PRIMARY KEY,
    JobPostingId      INT NOT NULL REFERENCES JobPostings(Id),
    FullName          NVARCHAR(200) NOT NULL,
    DateOfBirth       DATE NULL,
    Gender            NVARCHAR(10) NULL,
    Phone             NVARCHAR(20) NULL,
    Email             NVARCHAR(200) NULL,
    NationalId        NVARCHAR(20) NULL,
    Address           NVARCHAR(500) NULL,
    EducationLevel    NVARCHAR(100) NULL,
    EmergencyContact  NVARCHAR(200) NULL,
    PreferredStoreId  INT NULL REFERENCES Stores(Id),
    AnswersJson       NVARCHAR(MAX) NULL,
    Status            NVARCHAR(20) NOT NULL DEFAULT 'New'
                      CONSTRAINT CK_JobApplications_Status CHECK (Status IN ('New','Screening','Interview','Offer','Hired','Rejected')),
    EmployeeId        INT NULL REFERENCES Employees(Id),
    Notes             NVARCHAR(MAX) NULL,
    SubmittedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    ReviewedBy        INT NULL,
    ReviewedAt        DATETIME2 NULL
);
GO

IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='CareerBlogPosts' AND xtype='U')
CREATE TABLE CareerBlogPosts (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    Title         NVARCHAR(300) NOT NULL,
    Slug          NVARCHAR(300) NOT NULL,
    Summary       NVARCHAR(1000) NULL,
    Content       NVARCHAR(MAX) NULL,
    CoverImageUrl NVARCHAR(1000) NULL,
    IsPublished   BIT NOT NULL DEFAULT 0,
    PublishedAt   DATETIME2 NULL,
    CreatedAt     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt     DATETIME2 NULL,
    CONSTRAINT UQ_CareerBlogPosts_Slug UNIQUE (Slug)
);
GO

-- Seed default page sections
IF NOT EXISTS (SELECT 1 FROM CareerPageSections WHERE SectionKey = 'hero')
INSERT INTO CareerPageSections (SectionKey, Title, Subtitle, Content, SortOrder, IsActive) VALUES
('hero', N'Gia nhập Passion Cafe', N'Cơ hội nghề nghiệp trong ngành F&B', N'<p>Khám phá môi trường làm việc năng động, chuyên nghiệp và đầy cơ hội phát triển.</p>', 1, 1),
('about', N'Về chúng tôi', N'Passion Cafe', N'<p>Passion Cafe là chuỗi cà phê với nhiều thương hiệu trên khắp TP.HCM. Chúng tôi tin rằng thành công đến từ từng con người trong đội ngũ.</p>', 2, 1),
('vision', N'Tầm nhìn & Sứ mệnh', NULL, N'<p><strong>Tầm nhìn:</strong> Trở thành thương hiệu F&B được yêu thích nhất tại Việt Nam.</p><p><strong>Sứ mệnh:</strong> Mang đến trải nghiệm cà phê tuyệt vời và môi trường làm việc tích cực.</p>', 3, 1),
('brands', N'Thương hiệu của chúng tôi', NULL, N'<p>Betea · Deer · Passio · Passion Coffee</p>', 4, 1),
('why_join', N'Vì sao gia nhập', NULL, NULL, 5, 1),
('benefits', N'Phúc lợi', NULL, NULL, 6, 1),
('contact', N'Liên hệ tuyển dụng', NULL, N'<p>Email: recruitment@passioncafe.vn</p><p>Hotline: 0900 000 000</p>', 7, 1);
GO

UPDATE CareerPageSections SET ExtraJson = N'{"items":[{"icon":"heart","title":"Tận tâm","text":"Chúng tôi trân trọng từng thành viên trong đội ngũ."},{"icon":"star","title":"Xuất sắc","text":"Luôn hướng tới chất lượng cao nhất trong mọi việc làm."},{"icon":"shield","title":"Tin cậy","text":"Làm việc với sự trung thực và tinh thần đồng đội."},{"icon":"light","title":"Đổi mới","text":"Không ngừng học hỏi và cải tiến."}]}' WHERE SectionKey = 'why_join' AND ExtraJson IS NULL;
GO

UPDATE CareerPageSections SET ExtraJson = N'{"items":[{"icon":"discount","title":"Giảm giá sản phẩm","text":"Ưu đãi dành cho nhân viên."},{"icon":"money","title":"Thu nhập cạnh tranh","text":"Lương thưởng theo hiệu suất."},{"icon":"book","title":"Đào tạo","text":"Chương trình phát triển nghề nghiệp."},{"icon":"party","title":"Hoạt động team","text":"Gắn kết đồng nghiệp thường xuyên."}]}' WHERE SectionKey = 'benefits' AND ExtraJson IS NULL;
GO
