sudo rm -rf /var/www/html/TacticalFormationUnity
sudo rm -rf /opt/TacticalFormationUnity_relay_server
sudo cp -r ~/TacticalFormationUnity/webgl-build /var/www/html/TacticalFormationUnity
sudo cp -r ~/TacticalFormationUnity/Server /opt/TacticalFormationUnity_relay_server
sudo chown -R $USER:$USER /opt/TacticalFormationUnity_relay_server
cd /opt/TacticalFormationUnity_relay_server
npm install
pm2 restart relay-server.js || pm2 start relay-server.js
sudo chown -R www-data:www-data /var/www/html/TacticalFormationUnity
sudo chmod -R 755 /var/www/html/TacticalFormationUnity