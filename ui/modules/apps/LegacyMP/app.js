angular.module('beamng.apps').directive('legacyMp', ['bngApi', function (bngApi) {
  return {
    restrict: 'E',
    replace: false,
    templateUrl: 'modules/apps/LegacyMP/app.html',
    link: function (scope) {
      var savedLayout = 'Default';
      try { savedLayout = localStorage.getItem('LegacyMPLayout') || 'Default'; } catch (_) { }
      if (['Default', 'Compact', 'Wide'].indexOf(savedLayout) < 0) savedLayout = 'Default';
      scope.lmp = { state: 'Offline', peerCount: 0, maxPlayers: 10, peers: [], vehicles: [], rtt: null, theme: 'Dark', accent: '#E9430A', tab: 'Overview', layout: savedLayout };
      scope.lmpSaveLayout = function () {
        try { localStorage.setItem('LegacyMPLayout', scope.lmp.layout); } catch (_) { }
      };
      var previousTraffic = null;
      scope.$on('LMPStatus', function (_, data) {
        scope.$evalAsync(function () {
          if (!data) return;
          scope.lmp.state = data.state || 'Offline';
          scope.lmp.theme = data.uiTheme === 'Light' ? 'Light' : 'Dark';
          scope.lmp.accent = /^#[0-9A-Fa-f]{6}$/.test(data.accentHex || '') ? data.accentHex : '#E9430A';
          scope.lmp.ghostMode = data.ghostMode === true;
          var hex = scope.lmp.accent;
          var luminance = 0.2126 * parseInt(hex.substr(1, 2), 16) +
            0.7152 * parseInt(hex.substr(3, 2), 16) +
            0.0722 * parseInt(hex.substr(5, 2), 16);
          scope.lmp.accentStyle = {background: hex, borderColor: hex,
            color: luminance > 155 ? '#111' : '#fff'};
          scope.lmp.peerCount = data.peerCount || 0;
          scope.lmp.maxPlayers = data.maxPlayers || 10;
          scope.lmp.peers = data.peers || [];
          scope.lmp.peerDetails = data.peerDetails || [];
          scope.lmp.role = data.role;
          scope.lmp.host = data.host;
          scope.lmp.port = data.port;
          scope.lmp.networkRate = data.networkRate;
          scope.lmp.convoyLeader = data.convoyLeader || null;
          scope.lmp.trafficCount = data.trafficCount || 0;
          scope.lmp.assetErrors = data.assetErrors || [];
          if (data.quick) {
            var labels = ['Wait', 'Go', 'Stop', 'Here', 'Follow me', 'Hold on'];
            scope.lmp.quick = data.quick.nickname + ': ' + labels[data.quick.code - 1];
          } else scope.lmp.quick = null;
          scope.lmp.marker = data.marker || null;
          scope.lmp.checkpoint = data.checkpoint || null;
          scope.lmp.hostSpawn = data.hostSpawn || null;
          scope.lmp.checkpointDistance = data.checkpointDistance == null ? null :
            data.checkpointDistance < 1000 ? data.checkpointDistance + ' m' :
              (data.checkpointDistance / 1000).toFixed(1) + ' km';
          scope.lmp.markerDistance = data.markerDistance == null ? null :
            data.markerDistance < 1000 ? data.markerDistance + ' m' :
              (data.markerDistance / 1000).toFixed(1) + ' km';
          scope.lmp.vehicles = (data.vehicles || []).map(function (vehicle) {
            vehicle.distanceText = vehicle.distance == null ? '—' :
              vehicle.distance < 1000 ? vehicle.distance + ' m' : (vehicle.distance / 1000).toFixed(1) + ' km';
            return vehicle;
          });
          scope.lmp.trafficVehicles = scope.lmp.vehicles.filter(function (vehicle) {
            return vehicle.id.indexOf('traffic:') === 0;
          });
          var byId = {};
          scope.lmp.vehicles.forEach(function (vehicle) { byId[vehicle.id] = vehicle; });
          scope.lmp.peerDetails.forEach(function (peer) {
            peer.vehicle = byId[peer.id] || null;
          });
          scope.lmp.localTime = new Date().toLocaleTimeString('en-GB', {hour12: false});
          scope.lmp.rtt = data.rtt;
          scope.lmp.jitter = data.jitter;
          scope.lmp.loss = data.loss;
          var seconds = data.sessionSeconds || 0;
          scope.lmp.sessionTime = Math.floor(seconds / 3600) + ':' +
            ('0' + Math.floor(seconds / 60) % 60).slice(-2) + ':' +
            ('0' + seconds % 60).slice(-2);
          var total = data.totalSeconds || 0;
          scope.lmp.totalTime = Math.floor(total / 3600) + ':' +
            ('0' + Math.floor(total / 60) % 60).slice(-2);
          scope.lmp.sessionDistance = ((data.sessionMeters || 0) / 1000).toFixed(1);
          scope.lmp.totalDistance = ((data.totalMeters || 0) / 1000).toFixed(1);
          scope.lmp.error = data.error;
          scope.lmp.room = data.room;
          scope.lmp.nickname = data.nickname;
          scope.lmp.packetsSent = data.packetsSent || 0;
          scope.lmp.packetsReceived = data.packetsReceived || 0;
          scope.lmp.bytesSent = data.bytesSent || 0;
          scope.lmp.bytesReceived = data.bytesReceived || 0;
          var now = Date.now();
          if (previousTraffic && now > previousTraffic.at &&
              scope.lmp.bytesSent >= previousTraffic.sent &&
              scope.lmp.bytesReceived >= previousTraffic.received) {
            var seconds = (now - previousTraffic.at) / 1000;
            scope.lmp.sendRate = Math.round((scope.lmp.bytesSent - previousTraffic.sent) / seconds);
            scope.lmp.receiveRate = Math.round((scope.lmp.bytesReceived - previousTraffic.received) / seconds);
          }
          previousTraffic = {at: now, sent: scope.lmp.bytesSent, received: scope.lmp.bytesReceived};
        });
      });
      scope.lmpConnect = function () { bngApi.engineLua('btGameplay.connect()'); };
      scope.lmpDisconnect = function () { bngApi.engineLua('btGameplay.disconnect()'); };
      scope.lmpReconnect = function () { bngApi.engineLua('btGameplay.reconnect()'); };
      scope.lmpRefreshVehicles = function () { bngApi.engineLua('btGameplay.refreshVehicles()'); };
      scope.lmpFollow = function (id) {
        if (!/^[a-fA-F0-9]+$/.test(id)) return;
        bngApi.engineLua("btGameplay.followPlayer('" + id + "')");
      };
      scope.lmpLeaveConvoy = function () { bngApi.engineLua('btGameplay.leaveConvoy()'); };
      scope.lmpSpawnTraffic = function () { bngApi.engineLua('btGameplay.spawnTraffic()'); };
      scope.lmpClearTraffic = function () { bngApi.engineLua('btGameplay.clearTraffic()'); };
      scope.lmpToggleGhost = function () {
        bngApi.engineLua('btGameplay.setGhostMode(' + (!scope.lmp.ghostMode) + ')');
      };
      scope.lmpSendQuick = function (code) {
        bngApi.engineLua('btGameplay.sendQuick(' + (parseInt(code, 10) || 1) + ')');
      };
      scope.lmpRecommend = function () {
        if (scope.lmp.state !== 'connected' || scope.lmp.rtt == null) {
          scope.lmp.recommendation = 'Offline';
          return;
        }
        var ping = Number(scope.lmp.rtt) || 0;
        var jitter = Number(scope.lmp.jitter) || 0;
        var loss = Number(scope.lmp.loss) || 0;
        scope.lmp.recommendation = loss >= 3 || jitter >= 25 || ping >= 140 ? 'Stable' :
          loss >= 1 || jitter >= 12 || ping >= 70 ? 'Balanced' : 'Low latency';
      };
      scope.lmpMarkHere = function () { bngApi.engineLua('btGameplay.markHere()'); };
      scope.lmpSetCheckpoint = function () { bngApi.engineLua('btGameplay.setCheckpoint()'); };
      scope.lmpCheckpointHit = function () { bngApi.engineLua('btGameplay.checkpointHit()'); };
      scope.lmpGroupTeleport = function () { bngApi.engineLua('btGameplay.groupTeleport()'); };
      scope.lmpSetHostSpawn = function () { bngApi.engineLua('btGameplay.setHostSpawn()'); };
      scope.lmpGoToHostSpawn = function () { bngApi.engineLua('btGameplay.goToHostSpawn()'); };
      scope.lmpSaveSession = function () { bngApi.engineLua('btGameplay.saveSession()'); };
      scope.lmpRestoreSession = function () { bngApi.engineLua('btGameplay.restoreSession()'); };
      scope.lmpTeleport = function (id) {
        if (!/^[a-zA-Z0-9]+$/.test(id)) return;
        bngApi.engineLua("btGameplay.teleportToPlayer('" + id + "')");
      };
      bngApi.engineLua('btGameplay.requestStatus()');
    }
  };
}]);
