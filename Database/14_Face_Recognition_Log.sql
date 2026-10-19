    -- Lịch sử nhận diện khuôn mặt do AI camera ghi nhận (đã điều tiết tần suất ở AI).
    -- Cho phép admin/quản lý xem lại từng nhân viên được camera nhận diện lúc nào, ở đâu.
    USE WorkforceManagement;
    GO

    IF NOT EXISTS (
        SELECT 1 FROM sys.tables WHERE name = 'FaceRecognitionLogs')
    BEGIN
        CREATE TABLE FaceRecognitionLogs (
            Id            BIGINT IDENTITY(1,1) PRIMARY KEY,
            EmployeeId    INT NOT NULL,
            StoreId       INT NULL,
            Confidence    DECIMAL(5,2) NOT NULL CONSTRAINT DF_FaceRecLog_Confidence DEFAULT (0),
            RecognizedAt  DATETIME2 NOT NULL CONSTRAINT DF_FaceRecLog_RecognizedAt DEFAULT (SYSDATETIME()),
            CONSTRAINT FK_FaceRecLog_Employee FOREIGN KEY (EmployeeId)
                REFERENCES Employees(Id) ON DELETE CASCADE,
            CONSTRAINT FK_FaceRecLog_Store FOREIGN KEY (StoreId)
                REFERENCES Stores(Id) ON DELETE SET NULL
        );

        CREATE INDEX IX_FaceRecLog_Employee_Time
            ON FaceRecognitionLogs (EmployeeId, RecognizedAt DESC);
    END
    GO
