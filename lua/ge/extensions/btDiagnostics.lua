-- LegacyMP in-game network counters for launcher diagnostics.
local M={}
local FILE='settings/legacyMP-diagnostics.json'
local lastWrite=-30

function M.write(status,clock,force)
  if type(status)~='table' or type(clock)~='number' then return end
  if not force and clock-lastWrite<15 then return end
  lastWrite=clock
  pcall(jsonWriteFile,FILE,{
    version=status.version,protocolVersion=status.protocol_version,
    state=status.state,room=status.room,role=status.role,
    peers=status.peer_count,rttMs=status.rtt_ms,jitterMs=status.jitter_ms,
    lossPct=status.packet_loss_pct,packetsSent=status.packets_sent,
    packetsReceived=status.packets_received,bytesSent=status.bytes_sent,
    bytesReceived=status.bytes_received,lastError=status.last_error,
    recentErrors=status.recent_errors
  },true)
end

return M
