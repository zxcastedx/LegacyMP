angular.module('beamng.apps').directive('legacyMpNet', [function () {
  return {
    restrict: 'E',
    templateUrl: 'modules/apps/LegacyMPNet/app.html',
    link: function (scope) {
      scope.lmpNet = {state: 'Offline', ping: '-', loss: 0, peers: 0, theme: 'Dark'};
      scope.$on('LMPStatus', function (_, data) {
        if (!data) return;
        scope.$evalAsync(function () {
          scope.lmpNet.state = data.state || 'Offline';
          scope.lmpNet.ping = data.rtt == null ? '-' : data.rtt;
          scope.lmpNet.loss = data.loss || 0;
          scope.lmpNet.peers = data.peerCount || 0;
          scope.lmpNet.theme = data.uiTheme === 'Light' ? 'Light' : 'Dark';
          scope.lmpNet.accent = /^#[0-9A-Fa-f]{6}$/.test(data.accentHex || '') ? data.accentHex : '#E9430A';
        });
      });
    }
  };
}]);
