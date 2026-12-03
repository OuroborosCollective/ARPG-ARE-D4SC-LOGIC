ARG NODE_IMAGE
ARG DOTNET_IMAGE
FROM ${NODE_IMAGE} AS node
FROM ${DOTNET_IMAGE}
ARG ASHEN_RUNNER_UID
ARG ASHEN_RUNNER_GID
COPY --from=node /usr/local/bin/node /usr/local/bin/node
RUN apt-get update && apt-get install -y --no-install-recommends git python3 \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --non-unique --gid "$ASHEN_RUNNER_GID" ashen-collector \
    && useradd --uid "$ASHEN_RUNNER_UID" --gid ashen-collector --create-home \
        --home-dir /home/ashen-collector --shell /usr/sbin/nologin ashen-collector
USER ashen-collector
