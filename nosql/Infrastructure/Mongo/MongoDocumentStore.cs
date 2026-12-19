using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Infrastructure.Mongo;

internal sealed class MongoDocumentStore(IMongoDatabase database)
{
    public IMongoCollection<BsonDocument> Collection(string name) => database.GetCollection<BsonDocument>(name);

    public Task<bool> Exists(string collection, string field, ObjectId id) =>
        Collection(collection).Find(Builders<BsonDocument>.Filter.Eq(field, id)).Limit(1).AnyAsync();

    public Task<BsonDocument?> Find(string collection, ObjectId id) =>
        Collection(collection).Find(new BsonDocument("_id", id)).FirstOrDefaultAsync()!;

    public Task Insert(string collection, BsonDocument document) => Collection(collection).InsertOneAsync(document);

    public async Task<bool> Replace(string collection, ObjectId id, BsonDocument document) =>
        (await Collection(collection).ReplaceOneAsync(new BsonDocument("_id", id), document)).MatchedCount > 0;

    public async Task<bool> Delete(string collection, ObjectId id) =>
        (await Collection(collection).DeleteOneAsync(new BsonDocument("_id", id))).DeletedCount > 0;
}
