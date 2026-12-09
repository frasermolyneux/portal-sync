using System.Net;
using Moq;

using MX.Api.Abstractions;
using MX.Observability.ApplicationInsights.Jobs;
using XtremeIdiots.Portal.Repository.Api.Client.V1;

namespace XtremeIdiots.Portal.Sync.App.Tests.Functions;

public class ConnectedPlayerTagReconciliationSyncTests
{
    private readonly Mock<IRepositoryApiClient> repositoryApiClientMock = new(MockBehavior.Loose) { DefaultValue = DefaultValue.Mock };
    private readonly Mock<IJobTelemetry> jobTelemetryMock = new();

    public ConnectedPlayerTagReconciliationSyncTests()
    {
        jobTelemetryMock
            .Setup(x => x.ExecuteAsync(It.IsAny<string>(), It.IsAny<Func<Task>>(), It.IsAny<Dictionary<string, string>?>()))
            .Returns<string, Func<Task>, Dictionary<string, string>?>((_, action, _) => action());
    }

    [Fact]
    public async Task RunConnectedPlayerTagReconciliationSync_CallsRepositoryReconciliationEndpoint()
    {
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Setup(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResult(HttpStatusCode.OK));

        var sut = new ConnectedPlayerTagReconciliationSync(
            repositoryApiClientMock.Object,
            jobTelemetryMock.Object);

        await sut.RunConnectedPlayerTagReconciliationSync(null);

        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Verify(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()), Times.Once);

        jobTelemetryMock.Verify(x => x.ExecuteAsync(
                nameof(ConnectedPlayerTagReconciliationSync.RunConnectedPlayerTagReconciliationSync),
                It.IsAny<Func<Task>>(),
                It.IsAny<Dictionary<string, string>?>()),
            Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReconciliationFailure_IsReportedThroughBothTriggers(bool manual)
    {
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Setup(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResult(HttpStatusCode.ServiceUnavailable));
        var sut = new ConnectedPlayerTagReconciliationSync(repositoryApiClientMock.Object, jobTelemetryMock.Object);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => manual
            ? sut.RunConnectedPlayerTagReconciliationSyncManual(null!)
            : sut.RunConnectedPlayerTagReconciliationSync(null));

        Assert.Contains("ServiceUnavailable", exception.Message);
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Verify(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()), Times.Once);
        jobTelemetryMock.Verify(x => x.ExecuteAsync(
            nameof(ConnectedPlayerTagReconciliationSync.RunConnectedPlayerTagReconciliationSync),
            It.IsAny<Func<Task>>(), It.IsAny<Dictionary<string, string>?>()), Times.Once);
    }

    [Fact]
    public async Task ManualTrigger_RunsReconciliationThroughScheduledJobTelemetry()
    {
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Setup(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResult(HttpStatusCode.OK));
        var sut = new ConnectedPlayerTagReconciliationSync(repositoryApiClientMock.Object, jobTelemetryMock.Object);

        await sut.RunConnectedPlayerTagReconciliationSyncManual(null!);

        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Verify(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()), Times.Once);
        jobTelemetryMock.Verify(x => x.ExecuteAsync(
            nameof(ConnectedPlayerTagReconciliationSync.RunConnectedPlayerTagReconciliationSync),
            It.IsAny<Func<Task>>(), It.IsAny<Dictionary<string, string>?>()), Times.Once);
    }

    [Fact]
    public async Task RepositoryException_PropagatesWithoutRetry()
    {
        var failure = new HttpRequestException("Repository unavailable");
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Setup(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        var sut = new ConnectedPlayerTagReconciliationSync(repositoryApiClientMock.Object, jobTelemetryMock.Object);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => sut.RunConnectedPlayerTagReconciliationSync(null));

        Assert.Same(failure, exception);
        Mock.Get(repositoryApiClientMock.Object.DataMaintenance.V1)
            .Verify(x => x.ReconcileConnectedPlayerTags(It.IsAny<CancellationToken>()), Times.Once);
    }
}
