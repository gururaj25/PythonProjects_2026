using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Persistence;

public class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.ToTable("Notes");
        builder.Property(n => n.Title).HasMaxLength(Note.TitleMaxLength).IsRequired();
        builder.Property(n => n.Content).IsRequired();
        builder.Property(n => n.ContentFormat).HasMaxLength(20).HasDefaultValue(ContentFormats.Plain);

        builder.HasOne(n => n.User)
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Soft-deleted notes are invisible to the entire application by default.
        builder.HasQueryFilter(n => !n.IsDeleted);

        builder.HasOne(n => n.Category)
            .WithMany(c => c.Notes)
            .HasForeignKey(n => n.CategoryId)
            .OnDelete(DeleteBehavior.SetNull); // or DeleteBehavior.NoAction / Restrict

        builder.HasIndex(n => new { n.UserId, n.IsDeleted, n.UpdatedDate })
            .IsDescending(false, false, true);     // hot query: my notes, newest first
        builder.HasIndex(n => n.CategoryId);
        builder.HasIndex(n => n.Title);
        builder.HasIndex(n => n.UserId);
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.Property(c => c.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(Category.DescriptionMaxLength);

        // Restrict (not Cascade): SQL Server rejects two cascade paths from AspNetUsers to Notes
        // (User->Notes, and User->Categories->Notes via SET NULL). Users are deactivated, never hard-deleted.
        // Deleting a category still nulls Notes.CategoryId through the Note->Category SET NULL rule.
        builder.HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.UserId, c.Name }).IsUnique();
    }
}

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");
        builder.Property(t => t.Name).HasMaxLength(Tag.NameMaxLength).IsRequired();

        // Restrict (not Cascade): Notes->User and Tags->User both cascading would create multiple
        // cascade paths to NoteTags on SQL Server. Users are deactivated, never hard-deleted.
        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => new { t.UserId, t.Name }).IsUnique();
    }
}

public class NoteTagConfiguration : IEntityTypeConfiguration<NoteTag>
{
    public void Configure(EntityTypeBuilder<NoteTag> builder)
    {
        builder.ToTable("NoteTags");
        builder.HasKey(nt => new { nt.NoteId, nt.TagId });

        builder.HasOne(nt => nt.Note)
            .WithMany(n => n.NoteTags)
            .HasForeignKey(nt => nt.NoteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(nt => nt.Tag)
            .WithMany(t => t.NoteTags)
            .HasForeignKey(nt => nt.TagId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(nt => nt.TagId);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.Property(a => a.Action).HasMaxLength(AuditLog.ActionMaxLength).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(AuditLog.EntityTypeMaxLength);
        builder.Property(a => a.EntityId).HasMaxLength(AuditLog.EntityIdMaxLength);
        builder.Property(a => a.IpAddress).HasMaxLength(AuditLog.IpMaxLength);
        builder.Property(a => a.Detail).HasMaxLength(AuditLog.DetailMaxLength);
        builder.Property(a => a.UserId).HasMaxLength(450); // matches Identity key length

        builder.HasIndex(a => a.TimestampUtc);
        builder.HasIndex(a => new { a.UserId, a.TimestampUtc });
        builder.HasIndex(a => a.Action);
    }
}
