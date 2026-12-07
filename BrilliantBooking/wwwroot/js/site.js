window.refreshReserveIcons = function () {
    if (window.lucide) {
        window.lucide.createIcons();
    }
};

window.setDarkMode = function (enabled) {
    document.documentElement.classList.toggle('dark', enabled);
};

window.setCookie = function (name, value, days = 30) {
    const maxAge = Math.max(0, Math.floor(days * 24 * 60 * 60));
    const secure = location.protocol === 'https:' ? '; Secure' : '';

    document.cookie = `${encodeURIComponent(name)}=${encodeURIComponent(value)}; path=/; max-age=${maxAge}; SameSite=Strict${secure}`;
};

window.removeCookie = function (name) {
    document.cookie = `${encodeURIComponent(name)}=; path=/; max-age=0; SameSite=Strict${location.protocol === 'https:' ? '; Secure' : ''}`;
};

window.locationHelper = {
    /*getPosition: function () {

        return new Promise((resolve) => {

            if (!navigator.geolocation) {
                resolve(null);
                return;
            }

            navigator.geolocation.getCurrentPosition(
                function (position) {

                    resolve(position);
                },
                function () {

                    resolve(null);
                });
        });
    }*/
    getLocation: function () {
        return new Promise((resolve) => {

            if (!navigator.geolocation) {
                resolve(null);
                return;
            }

            navigator.geolocation.getCurrentPosition(
                async function (position) {

                    console.log(position);
                    const c = position.coords;

                    try {

                        const response = await fetch(
                            `https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=${c.latitude}&lon=${c.longitude}`
                        );

                        const data = await response.json();

                        resolve({
                            latitude: c.latitude,
                            longitude: c.longitude,
                            accuracy: c.accuracy,
                            altitude: c.altitude,
                            altitudeAccuracy: c.altitudeAccuracy,
                            heading: c.heading,
                            speed: c.speed,
                            timestamp: position.timestamp,

                            city:
                                data.address?.city ||
                                "",
                            town: data.address?.town ||
                                data.address?.village ||
                                "",
                            state:
                                data.address?.state || "",

                            country:
                                data.address?.country || "",

                            countryCode:
                                (data.address?.country_code || "")
                                    .toUpperCase()
                        });
                    }
                    catch {
                        resolve({
                            latitude: c.latitude,
                            longitude: c.longitude,
                            accuracy: c.accuracy,
                            altitude: c.altitude,
                            altitudeAccuracy: c.altitudeAccuracy,
                            heading: c.heading,
                            speed: c.speed,
                            timestamp: position.timestamp,

                            city: "",
                            state: "",
                            country: "",
                            countryCode: ""
                        });
                    }
                },
                function (error) {
                    console.warn(
                        "Geolocation unavailable:",
                        error.code,
                        error.message);

                    resolve(null);
                },
                {
                    enableHighAccuracy: false,
                    timeout: 10000,
                    maximumAge: 300000
                });
        });
    }
};
/*window.locationHelper = {
    getLocation: async function () {

        if (!navigator.geolocation) {
            throw new Error("Geolocation not supported");
        }

        const position = await new Promise((resolve, reject) => {
            navigator.geolocation.getCurrentPosition(resolve, reject);
        });

        const lat = position.coords.latitude;
        const lon = position.coords.longitude;

        const response = await fetch(
            `https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=${lat}&lon=${lon}`
        );

        const data = await response.json();

        return {
            latitude: lat,
            longitude: lon,
            city:
                data.address.city ||
                data.address.town ||
                data.address.village ||
                "",
            state: data.address.state || "",
            country: data.address.country || "",
            countryCode: (data.address.country_code || "").toUpperCase()
        };
    }
};*/
window.locationService = {

    async getIpLocation() {
        try {
            const response = await fetch("http://ip-api.com/json/");
            console.log(response);
            const data = await response.json();

            return {
                status: data.status,
                country: data.country,
                countryCode: data.countryCode,
                region: data.region,
                regionName: data.regionName,
                city: data.city,
                zip: data.zip,
                lat: data.lat,
                lon: data.lon,
                timezone: data.timezone,
                isp: data.isp,
                query: data.query
            };
        }
        catch (error) {
            console.error(error);
            return null;
        }
    }
};

window.timeZoneHelper = {
    getTimeZone: function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone;
    }
};
