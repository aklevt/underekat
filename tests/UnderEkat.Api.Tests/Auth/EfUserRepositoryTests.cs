using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Tests.Auth;

public class EfUserRepositoryTests
{
    [Test]
    public void test_Add_LoginTaken()
    {
        var failure = CreateFailure(PostgresErrorCodes.UniqueViolation, UnderEkatDbContext.UniqueLoginIndexName);
        using var db = new FailingDbContext(failure);
        var repository = new EfUserRepository(db);
        var user = new User("username", "test-hash");

        Assert.ThrowsAsync<LoginAlreadyTakenException>(() => repository.AddAsync(user));

        Assert.That(db.Entry(user).State, Is.EqualTo(EntityState.Detached));
    }

    [TestCase(PostgresErrorCodes.UniqueViolation, "PK_users")]
    [TestCase(PostgresErrorCodes.NotNullViolation, UnderEkatDbContext.UniqueLoginIndexName)]
    public void test_Add_OtherDatabaseError(string code, string constraint)
    {
        var failure = CreateFailure(code, constraint);
        using var db = new FailingDbContext(failure);
        var repository = new EfUserRepository(db);

        var exception = Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.AddAsync(new User("username", "test-hash")));
         Assert.That(exception, Is.SameAs(failure));
    }

    [Test]
    public void test_Model_UniqueLogin()
    {
        using var db = new FailingDbContext(new DbUpdateException());
        var user = db.Model.FindEntityType(typeof(User))!;
        var indexes = user.GetIndexes();

        var index = indexes.Single(i =>
        {
            var property = i.Properties.Single();
            var propertyName = property.Name;

            return propertyName == "NormalizedLogin";
        });

        Assert.That(index.IsUnique, Is.True);
        Assert.That(index.GetDatabaseName(), Is.EqualTo(UnderEkatDbContext.UniqueLoginIndexName));
    }

    private static DbUpdateException CreateFailure(string code, string constraint)
    {
        var postgresException = new PostgresException(
            "Test database error", "ERROR", "ERROR", code, constraintName: constraint);
        return new DbUpdateException("Test save error", postgresException);
    }

    private class FailingDbContext : UnderEkatDbContext
    {
        private readonly DbUpdateException failure;

        public FailingDbContext(DbUpdateException failure)
            : base(new DbContextOptionsBuilder<UnderEkatDbContext>()
                .UseNpgsql("Host=localhost;Database=unused")
                .Options)
        {
            this.failure = failure;
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            throw failure;
        }
    }
}
