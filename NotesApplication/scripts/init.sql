-- Create AspNetRoles
CREATE TABLE [AspNetRoles] (
    [Id] nvarchar(450) NOT NULL PRIMARY KEY,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL
);

-- Create AspNetUsers
CREATE TABLE [AspNetUsers] (
    [Id] nvarchar(450) NOT NULL PRIMARY KEY,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    [DisplayName] nvarchar(100) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedDate] datetime2 NOT NULL,
    [LastLoginDate] datetime2 NULL
);

-- Create Categories
CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
    [UserId] nvarchar(450) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [CreatedDate] datetime2 NOT NULL,
    CONSTRAINT [FK_Categories_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

-- Create Notes
CREATE TABLE [Notes] (
    [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
    [UserId] nvarchar(450) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Content] nvarchar(max) NOT NULL,
    [ContentFormat] nvarchar(20) NOT NULL DEFAULT 'plain',
    [CategoryId] int NULL,
    [IsPinned] bit NOT NULL DEFAULT 0,
    [IsArchived] bit NOT NULL DEFAULT 0,
    [IsDeleted] bit NOT NULL DEFAULT 0,
    [DeletedDate] datetime2 NULL,
    [CreatedDate] datetime2 NOT NULL,
    [UpdatedDate] datetime2 NOT NULL,
    CONSTRAINT [FK_Notes_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Notes_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE SET NULL
);

-- Create Tags
CREATE TABLE [Tags] (
    [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
    [UserId] nvarchar(450) NOT NULL,
    [Name] nvarchar(50) NOT NULL,
    CONSTRAINT [FK_Tags_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);

-- Create Index for Tags
CREATE UNIQUE INDEX [IX_Tags_UserId_Name] ON [Tags] ([UserId], [Name]);

-- Create NoteTags
CREATE TABLE [NoteTags] (
    [NoteId] int NOT NULL,
    [TagId] int NOT NULL,
    CONSTRAINT [PK_NoteTags] PRIMARY KEY ([NoteId], [TagId]),
    CONSTRAINT [FK_NoteTags_Notes_NoteId] FOREIGN KEY ([NoteId]) REFERENCES [Notes] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_NoteTags_Tags_TagId] FOREIGN KEY ([TagId]) REFERENCES [Tags] ([Id]) ON DELETE CASCADE
);
