using System.Text;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Data;

/// <summary>
/// The only DbContext. Tables and columns are snake_case; the collation is fixed in the model so behaviour does not
/// depend on the server default (docs/database.md). Migrations are added one at a time, with dotnet-ef.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string Collation = "Latin1_General_100_CI_AI";

    public DbSet<User> Users => Set<User>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Chunk> Chunks => Set<Chunk>();
    public DbSet<Term> Terms => Set<Term>();
    public DbSet<ChunkTerm> ChunkTerms => Set<ChunkTerm>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Citation> Citations => Set<Citation>();
    public DbSet<UsageRecord> UsageRecords => Set<UsageRecord>();
    public DbSet<EvaluationRun> EvaluationRuns => Set<EvaluationRun>();
    public DbSet<EvaluationResult> EvaluationResults => Set<EvaluationResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.UseCollation(Collation);

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.PasswordHash).HasMaxLength(200);
            e.Property(x => x.Role).HasMaxLength(10);
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Document>(e =>
        {
            e.ToTable("documents");
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.MediaType).HasMaxLength(100);
            e.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            e.Property(x => x.Status).HasMaxLength(12);
            e.Property(x => x.FailureReason).HasMaxLength(500);
            e.HasIndex(x => x.Sha256).IsUnique().HasFilter("[deleted_at] IS NULL");
            e.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.DeletedAt == null);
        });

        modelBuilder.Entity<Chunk>(e =>
        {
            e.ToTable("chunks");
            e.Property(x => x.Heading).HasMaxLength(300);
            e.HasIndex(x => new { x.DocumentId, x.Ordinal }).IsUnique();
            e.HasOne(x => x.Document).WithMany(d => d.Chunks).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Document!.DeletedAt == null);
        });

        modelBuilder.Entity<Term>(e =>
        {
            e.ToTable("terms");
            e.Property(x => x.Value).HasMaxLength(100);
            e.HasIndex(x => x.Value).IsUnique();
        });

        modelBuilder.Entity<ChunkTerm>(e =>
        {
            e.ToTable("chunk_terms");
            e.HasKey(x => new { x.TermId, x.ChunkId });
            e.HasIndex(x => x.ChunkId);
            e.HasOne(x => x.Term).WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Chunk).WithMany().HasForeignKey(x => x.ChunkId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Chunk!.Document!.DeletedAt == null);
        });

        modelBuilder.Entity<Conversation>(e =>
        {
            e.ToTable("conversations");
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasIndex(x => new { x.UserId, x.UpdatedAt }).IsDescending(false, true);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Message>(e =>
        {
            e.ToTable("messages");
            e.Property(x => x.Role).HasMaxLength(10);
            e.Property(x => x.StopReason).HasMaxLength(20);
            e.HasIndex(x => new { x.ConversationId, x.CreatedAt });
            e.HasOne(x => x.Conversation).WithMany(c => c.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Citation>(e =>
        {
            e.ToTable("citations");
            e.Property(x => x.DocumentTitle).HasMaxLength(200);
            e.Property(x => x.QuotedText).HasMaxLength(2000);
            e.HasOne(x => x.Message).WithMany(m => m.Citations).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Chunk).WithMany().HasForeignKey(x => x.ChunkId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<UsageRecord>(e =>
        {
            e.ToTable("usage_records");
            e.Property(x => x.Provider).HasMaxLength(10);
            e.Property(x => x.Model).HasMaxLength(60);
            e.Property(x => x.CostUsd).HasPrecision(12, 6);
            e.HasIndex(x => x.MessageId).IsUnique();
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.Message).WithOne(m => m.Usage).HasForeignKey<UsageRecord>(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<EvaluationRun>(e =>
        {
            e.ToTable("evaluation_runs");
            e.Property(x => x.Provider).HasMaxLength(10);
            e.Property(x => x.Model).HasMaxLength(60);
            e.Property(x => x.SourceHitRate).HasPrecision(5, 4);
            e.Property(x => x.AbstainRate).HasPrecision(5, 4);
            e.Property(x => x.CostUsd).HasPrecision(12, 6);
        });

        modelBuilder.Entity<EvaluationResult>(e =>
        {
            e.ToTable("evaluation_results");
            e.Property(x => x.QuestionId).HasMaxLength(20);
            e.Property(x => x.Question).HasMaxLength(1000);
            e.Property(x => x.ExpectedDocument).HasMaxLength(260);
            e.Property(x => x.CitedDocuments).HasMaxLength(1000);
            e.HasOne(x => x.Run).WithMany(r => r.Results).HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    private static string ToSnakeCase(string name)
    {
        var sb = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                sb.Append('_');
            }
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
