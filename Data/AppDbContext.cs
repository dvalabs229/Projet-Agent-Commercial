using Agent24.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IDataProtectionKeyContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Commerce> Commerces => Set<Commerce>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();

    // Clés de Data Protection (cookies de connexion, jetons anti-falsification) : en base, pour survivre aux redémarrages
    // de Render (disque éphémère). Table « DataProtectionKeys » dans le schéma « app » (schéma par défaut ci-dessous).
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // En premier : configure les tables Identity (AspNetUsers, AspNetRoles...).
        base.OnModelCreating(modelBuilder);

        // Toutes les tables (application et Identity) sont dans le schéma PostgreSQL « app ».
        modelBuilder.HasDefaultSchema("app");

        // Les Id (Guid version 7) sont générés par l'application, jamais par la base. ValueGeneratedNever évite
        // qu'EF prenne un nouvel objet à Id déjà rempli, trouvé via une collection de navigation, pour un objet
        // existant (il ferait un UPDATE au lieu d'un INSERT).
        modelBuilder.Entity<Commerce>().Property(c => c.Id).ValueGeneratedNever();
        modelBuilder.Entity<Conversation>().Property(c => c.Id).ValueGeneratedNever();
        modelBuilder.Entity<Message>().Property(m => m.Id).ValueGeneratedNever();

        // Position : colonne interne d'ordre d'insertion, générée par la base (identité PostgreSQL).
        // « Always » : seule la base écrit cette valeur, toute tentative d'insertion manuelle est refusée.
        modelBuilder.Entity<Message>()
            .Property(m => m.Position)
            .ValueGeneratedOnAdd()
            .UseIdentityAlwaysColumn();

        // Lire les messages d'une conversation dans l'ordre d'insertion.
        modelBuilder.Entity<Message>()
            .HasIndex(m => new { m.ConversationId, m.Position });

        // Un identifiant WhatsApp ne peut être enregistré qu'une fois PAR CONVERSATION (et non globalement) :
        // un message envoyé d'un commerce à un autre porte le même identifiant des deux côtés.
        // PostgreSQL accepte plusieurs valeurs NULL dans un index unique.
        modelBuilder.Entity<Message>()
            .HasIndex(m => new { m.ConversationId, m.IdExterne })
            .IsUnique();

        // Enums stockés en texte ("Auto", "Entrant"...) plutôt qu'en nombre.
        modelBuilder.Entity<Message>()
            .Property(m => m.Sens)
            .HasConversion<string>();

        // Valeur par défaut "Texte" : les messages déjà en base restent du texte après la migration.
        modelBuilder.Entity<Message>()
            .Property(m => m.TypeContenu)
            .HasConversion<string>()
            .HasDefaultValue(TypeContenu.Texte);

        modelBuilder.Entity<Conversation>()
            .Property(c => c.Mode)
            .HasConversion<string>();

        // Un compte appartient à un commerce. Restrict : supprimer un commerce ne supprime jamais de comptes
        // en silence (la suppression est refusée tant qu'un compte y est rattaché).
        modelBuilder.Entity<ApplicationUser>()
            .HasOne(u => u.Commerce)
            .WithMany()
            .HasForeignKey(u => u.CommerceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Un utilisateur wuzapi (nom et jeton) n'appartient qu'à un seul commerce.
        // PostgreSQL accepte plusieurs valeurs NULL dans un index unique.
        modelBuilder.Entity<Commerce>()
            .HasIndex(c => c.NomSessionWuzapi)
            .IsUnique();

        modelBuilder.Entity<Commerce>()
            .HasIndex(c => c.TokenWuzapi)
            .IsUnique();

        modelBuilder.Entity<Conversation>()
            .Property(c => c.NumeroTelephone)
            .HasMaxLength(20);

        // Retrouver vite la conversation d'un client chez un commerçant.
        modelBuilder.Entity<Conversation>()
            .HasIndex(c => new { c.CommerceId, c.NumeroClient });
    }
}
